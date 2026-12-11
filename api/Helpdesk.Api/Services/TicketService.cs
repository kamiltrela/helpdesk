using Helpdesk.Api.Data;
using Helpdesk.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Api.Services;

public record TicketChanges(TicketStatus? Status, Priority? Priority, int? AssigneeId, bool Unassign = false);

/// <summary>
/// All ticket mutations go through here so that every change is written to the audit log
/// in the same transaction, and SLA rules are applied consistently.
/// </summary>
public class TicketService(HelpdeskDb db, TimeProvider clock)
{
    public async Task<Ticket> Create(int requesterId, string title, string description, Priority priority)
    {
        var now = clock.GetUtcNow();
        var t = new Ticket
        {
            Title = title.Trim(),
            Description = description.Trim(),
            Priority = priority,
            RequesterId = requesterId,
            CreatedAt = now,
            UpdatedAt = now,
        };
        SlaPolicy.Start(t);
        t.Audit.Add(Entry(requesterId, "created", now, newValue: $"{priority} priority"));
        db.Tickets.Add(t);
        await db.SaveChangesAsync();
        return t;
    }

    /// <returns>An error message, or null on success.</returns>
    public async Task<string?> Update(Ticket t, int actorId, TicketChanges c)
    {
        var now = clock.GetUtcNow();

        if (c.Status is { } status && status != t.Status)
        {
            var from = t.Status;
            t.Status = status;
            SlaPolicy.OnStatusChange(t, from, status, now);
            t.Audit.Add(Entry(actorId, "status changed", now, "status", from.ToString(), status.ToString()));
        }

        if (c.Priority is { } priority && priority != t.Priority)
        {
            var old = t.Priority;
            t.Priority = priority;
            SlaPolicy.Reprioritise(t, old);
            t.Audit.Add(Entry(actorId, "priority changed", now, "priority", old.ToString(), priority.ToString()));
        }

        if (c.Unassign && t.AssigneeId is not null)
        {
            var old = await NameOf(t.AssigneeId.Value);
            t.AssigneeId = null;
            t.Audit.Add(Entry(actorId, "unassigned", now, "assignee", old, null));
        }
        else if (c.AssigneeId is { } assigneeId && assigneeId != t.AssigneeId)
        {
            var assignee = await db.Users.FindAsync(assigneeId);
            if (assignee is null || assignee.Role == Role.Requester) return "Tickets can only be assigned to agents or admins.";
            var old = t.AssigneeId is { } oldId ? await NameOf(oldId) : null;
            t.AssigneeId = assigneeId;
            if (t.Status == TicketStatus.Open) // picking up a ticket starts work on it
            {
                t.Status = TicketStatus.InProgress;
                t.Audit.Add(Entry(actorId, "status changed", now, "status", nameof(TicketStatus.Open), nameof(TicketStatus.InProgress)));
            }
            t.Audit.Add(Entry(actorId, "assigned", now, "assignee", old, assignee.Name));
        }

        t.UpdatedAt = now;
        await db.SaveChangesAsync();
        return null;
    }

    public async Task<Comment> AddComment(Ticket t, int authorId, bool authorIsStaff, string body, bool isInternal)
    {
        var now = clock.GetUtcNow();
        var comment = new Comment
        {
            TicketId = t.Id,
            AuthorId = authorId,
            Body = body.Trim(),
            IsInternal = isInternal && authorIsStaff,
            CreatedAt = now,
        };
        t.Comments.Add(comment);

        // First public reply from staff meets the first-response target.
        if (authorIsStaff && !comment.IsInternal && t.FirstRespondedAt is null)
        {
            t.FirstRespondedAt = now;
            t.Audit.Add(Entry(authorId, "first response", now));
        }
        // A requester replying takes the ticket off "waiting on customer".
        if (!authorIsStaff && t.Status == TicketStatus.WaitingOnCustomer)
        {
            SlaPolicy.OnStatusChange(t, t.Status, TicketStatus.InProgress, now);
            t.Audit.Add(Entry(authorId, "status changed", now, "status", nameof(TicketStatus.WaitingOnCustomer), nameof(TicketStatus.InProgress)));
            t.Status = TicketStatus.InProgress;
        }
        t.Audit.Add(Entry(authorId, comment.IsInternal ? "internal note" : "replied", now));
        t.UpdatedAt = now;
        await db.SaveChangesAsync();
        return comment;
    }

    private async Task<string?> NameOf(int userId) => (await db.Users.FindAsync(userId))?.Name;

    private static AuditEntry Entry(int actorId, string action, DateTimeOffset at,
        string? field = null, string? oldValue = null, string? newValue = null) =>
        new() { ActorId = actorId, Action = action, Field = field, OldValue = oldValue, NewValue = newValue, At = at };
}
