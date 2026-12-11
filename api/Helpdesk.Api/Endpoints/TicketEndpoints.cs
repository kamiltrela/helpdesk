using System.Security.Claims;
using Helpdesk.Api.Data;
using Helpdesk.Api.Domain;
using Helpdesk.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Api.Endpoints;

public static class TicketEndpoints
{
    public static void MapTickets(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/tickets").RequireAuthorization();

        // Queues: ?queue=mine|unassigned|open|at-risk|breached|closed|all, plus optional ?q= search.
        g.MapGet("/", async (string? queue, string? q, ClaimsPrincipal p, HelpdeskDb db, TimeProvider clock) =>
        {
            var now = clock.GetUtcNow();
            var me = p.Id();
            IQueryable<Ticket> query = db.Tickets.Include(t => t.Requester).Include(t => t.Assignee);
            if (!p.IsStaff()) query = query.Where(t => t.RequesterId == me);

            var open = new[] { TicketStatus.Open, TicketStatus.InProgress, TicketStatus.WaitingOnCustomer };
            query = (queue ?? "open") switch
            {
                "mine" => query.Where(t => t.AssigneeId == me && open.Contains(t.Status)),
                "unassigned" => query.Where(t => t.AssigneeId == null && open.Contains(t.Status)),
                "closed" => query.Where(t => !open.Contains(t.Status)),
                "all" => query,
                _ => query.Where(t => open.Contains(t.Status)), // open, at-risk, breached
            };
            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim().ToLower();
                query = int.TryParse(term.TrimStart('#'), out var id)
                    ? query.Where(t => t.Id == id)
                    : query.Where(t => t.Title.ToLower().Contains(term) || t.Description.ToLower().Contains(term));
            }

            var tickets = (await query.ToListAsync()).Select(t => Map.Summary(t, now));
            tickets = queue switch
            {
                "at-risk" => tickets.Where(t => t.Sla.FirstResponse == SlaState.AtRisk || t.Sla.Resolution == SlaState.AtRisk),
                "breached" => tickets.Where(t => t.Sla.FirstResponse == SlaState.Breached || t.Sla.Resolution == SlaState.Breached),
                _ => tickets,
            };
            // Most urgent first: breached, then at risk, then by priority and nearest due date.
            return tickets
                .OrderBy(t => Urgency(t.Sla))
                .ThenByDescending(t => t.Priority)
                .ThenBy(t => t.Sla.ResolutionDueAt)
                .ToList();
        });

        g.MapGet("/{id:int}", async (int id, ClaimsPrincipal p, HelpdeskDb db, TimeProvider clock) =>
        {
            var t = await Load(db, id);
            if (t is null || !CanSee(p, t)) return Results.NotFound();
            var staff = p.IsStaff();
            var comments = t.Comments.Where(c => staff || !c.IsInternal).OrderBy(c => c.CreatedAt)
                .Select(c => new CommentDto(c.Id, Map.Person(c.Author), c.Body, c.IsInternal, c.CreatedAt)).ToList();
            var audit = staff
                ? t.Audit.OrderByDescending(a => a.At).ThenByDescending(a => a.Id)
                    .Select(a => new AuditDto(a.Id, Map.Person(a.Actor), a.Action, a.Field, a.OldValue, a.NewValue, a.At)).ToList()
                : null;
            return Results.Ok(new TicketDetailDto(Map.Summary(t, clock.GetUtcNow()), t.Description, comments, audit));
        });

        g.MapPost("/", async (CreateTicketRequest req, ClaimsPrincipal p, TicketService svc, HelpdeskDb db, TimeProvider clock) =>
        {
            var errors = new Dictionary<string, string[]>();
            if (string.IsNullOrWhiteSpace(req.Title) || req.Title.Length > 200) errors["title"] = ["Title is required (max 200 characters)."];
            if (string.IsNullOrWhiteSpace(req.Description)) errors["description"] = ["Describe the problem."];
            if (errors.Count > 0) return Results.ValidationProblem(errors);

            var t = await svc.Create(p.Id(), req.Title, req.Description, req.Priority);
            await db.Entry(t).Reference(x => x.Requester).LoadAsync();
            return Results.Created($"/api/tickets/{t.Id}", Map.Summary(t, clock.GetUtcNow()));
        });

        g.MapPatch("/{id:int}", async (int id, UpdateTicketRequest req, ClaimsPrincipal p, HelpdeskDb db, TicketService svc, TimeProvider clock) =>
        {
            var t = await Load(db, id);
            if (t is null || !CanSee(p, t)) return Results.NotFound();

            if (!p.IsStaff())
            {
                // Requesters may only close their own ticket or reopen a resolved one.
                var allowed = req.Priority is null && req.AssigneeId is null && !req.Unassign &&
                              (req.Status == TicketStatus.Closed ||
                               (req.Status == TicketStatus.Open && t.Status == TicketStatus.Resolved));
                if (!allowed) return Results.Forbid();
            }

            var error = await svc.Update(t, p.Id(), new TicketChanges(req.Status, req.Priority, req.AssigneeId, req.Unassign));
            if (error is not null) return Results.Problem(error, statusCode: 400);
            await db.Entry(t).Reference(x => x.Assignee).LoadAsync();
            return Results.Ok(Map.Summary(t, clock.GetUtcNow()));
        });

        g.MapPost("/{id:int}/comments", async (int id, CommentRequest req, ClaimsPrincipal p, HelpdeskDb db, TicketService svc) =>
        {
            if (string.IsNullOrWhiteSpace(req.Body))
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["body"] = ["Write a message."] });
            var t = await Load(db, id);
            if (t is null || !CanSee(p, t)) return Results.NotFound();
            var c = await svc.AddComment(t, p.Id(), p.IsStaff(), req.Body, req.IsInternal);
            await db.Entry(c).Reference(x => x.Author).LoadAsync();
            return Results.Created($"/api/tickets/{id}", new CommentDto(c.Id, Map.Person(c.Author), c.Body, c.IsInternal, c.CreatedAt));
        });
    }

    private static int Urgency(SlaDto s) =>
        s.FirstResponse == SlaState.Breached || s.Resolution == SlaState.Breached ? 0 :
        s.FirstResponse == SlaState.AtRisk || s.Resolution == SlaState.AtRisk ? 1 : 2;

    private static bool CanSee(ClaimsPrincipal p, Ticket t) => p.IsStaff() || t.RequesterId == p.Id();

    private static Task<Ticket?> Load(HelpdeskDb db, int id) =>
        db.Tickets
            .Include(t => t.Requester).Include(t => t.Assignee)
            .Include(t => t.Comments).ThenInclude(c => c.Author)
            .Include(t => t.Audit).ThenInclude(a => a.Actor)
            .AsSplitQuery()
            .SingleOrDefaultAsync(t => t.Id == id);
}
