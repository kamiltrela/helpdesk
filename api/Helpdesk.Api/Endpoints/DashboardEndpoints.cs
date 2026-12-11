using Helpdesk.Api.Data;
using Helpdesk.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Api.Endpoints;

public record DashboardDto(int Open, int Unassigned, int AtRisk, int Breached, int ResolvedLast7Days,
    double? MedianFirstResponseMinutes, double SlaMetPercentLast30Days, Dictionary<Priority, int> OpenByPriority);

public static class DashboardEndpoints
{
    public static void MapDashboard(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/dashboard", async (HelpdeskDb db, TimeProvider clock) =>
        {
            var now = clock.GetUtcNow();
            var all = await db.Tickets.AsNoTracking().ToListAsync();
            var open = all.Where(t => t.Status is TicketStatus.Open or TicketStatus.InProgress or TicketStatus.WaitingOnCustomer).ToList();
            var slas = open.Select(t => SlaPolicy.Evaluate(t, now)).ToList();

            var responded = all.Where(t => t.FirstRespondedAt is not null)
                .Select(t => (t.FirstRespondedAt!.Value - t.CreatedAt).TotalMinutes).Order().ToList();
            double? median = responded.Count == 0 ? null : responded[responded.Count / 2];

            var recent = all.Where(t => t.ResolvedAt > now.AddDays(-30)).ToList();
            var met = recent.Count(t => SlaPolicy.Evaluate(t, now).Resolution == SlaState.Met);

            return new DashboardDto(
                Open: open.Count,
                Unassigned: open.Count(t => t.AssigneeId is null),
                AtRisk: slas.Count(s => s.FirstResponse == SlaState.AtRisk || s.Resolution == SlaState.AtRisk),
                Breached: slas.Count(s => s.FirstResponse == SlaState.Breached || s.Resolution == SlaState.Breached),
                ResolvedLast7Days: all.Count(t => t.ResolvedAt > now.AddDays(-7)),
                MedianFirstResponseMinutes: median,
                SlaMetPercentLast30Days: recent.Count == 0 ? 100 : Math.Round(100.0 * met / recent.Count, 1),
                OpenByPriority: Enum.GetValues<Priority>().ToDictionary(p => p, p => open.Count(t => t.Priority == p)));
        }).RequireAuthorization("staff");
    }
}
