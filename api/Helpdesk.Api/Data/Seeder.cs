using Helpdesk.Api.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Helpdesk.Api.Data;

/// <summary>Creates demo users and a realistic spread of tickets relative to "now".</summary>
public static class Seeder
{
    public const string DemoPassword = "demo-password-not-secret";

    public static async Task Reset(HelpdeskDb db, TimeProvider clock)
    {
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
        await Seed(db, clock);
    }

    public static async Task Seed(HelpdeskDb db, TimeProvider clock)
    {
        if (await db.Users.AnyAsync()) return;

        var hasher = new PasswordHasher<User>();
        User U(string name, string email, Role role)
        {
            var u = new User { Name = name, Email = email, Role = role, IsDemo = true };
            u.PasswordHash = hasher.HashPassword(u, DemoPassword);
            return u;
        }

        var admin = U("Alex Admin", "admin@demo.helpdesk", Role.Admin);
        var priya = U("Priya Agent", "agent@demo.helpdesk", Role.Agent);
        var marco = U("Marco Rossi", "marco@demo.helpdesk", Role.Agent);
        var dana = U("Dana Requester", "requester@demo.helpdesk", Role.Requester);
        var sam = U("Sam Chen", "sam@demo.helpdesk", Role.Requester);
        db.Users.AddRange(admin, priya, marco, dana, sam);
        await db.SaveChangesAsync();

        var now = clock.GetUtcNow();

        Ticket T(User requester, string title, string description, Priority p, TimeSpan age,
            TicketStatus status = TicketStatus.Open, User? assignee = null, TimeSpan? firstResponseAfter = null,
            TimeSpan? resolvedAfter = null)
        {
            var created = now - age;
            var t = new Ticket
            {
                Title = title, Description = description, Priority = p, Status = status,
                RequesterId = requester.Id, AssigneeId = assignee?.Id,
                CreatedAt = created, UpdatedAt = created,
            };
            SlaPolicy.Start(t);
            t.Audit.Add(new AuditEntry { ActorId = requester.Id, Action = "created", NewValue = $"{p} priority", At = created });
            if (assignee is not null)
                t.Audit.Add(new AuditEntry { ActorId = assignee.Id, Action = "assigned", Field = "assignee", NewValue = assignee.Name, At = created + TimeSpan.FromMinutes(10) });
            if (firstResponseAfter is { } fr && assignee is not null)
            {
                t.FirstRespondedAt = created + fr;
                t.Comments.Add(new Comment { AuthorId = assignee.Id, Body = "Thanks for the report, looking into this now.", CreatedAt = created + fr });
                t.Audit.Add(new AuditEntry { ActorId = assignee.Id, Action = "first response", At = created + fr });
                t.UpdatedAt = created + fr;
            }
            if (resolvedAfter is { } ra)
            {
                t.ResolvedAt = created + ra;
                t.UpdatedAt = created + ra;
                t.Audit.Add(new AuditEntry { ActorId = assignee!.Id, Action = "status changed", Field = "status", OldValue = "InProgress", NewValue = status.ToString(), At = created + ra });
            }
            if (status == TicketStatus.WaitingOnCustomer) t.SlaPausedAt = now - TimeSpan.FromHours(2);
            return t;
        }

        db.Tickets.AddRange(
            T(dana, "Payment page returns 500 after card is declined",
                "When a customer's card is declined, the checkout shows a generic 500 instead of the decline message. Seen three times this morning.",
                Priority.Urgent, TimeSpan.FromMinutes(50)),
            T(sam, "Password reset emails not arriving",
                "Several users say they never got the reset email. Checked spam. Started yesterday afternoon.",
                Priority.High, TimeSpan.FromHours(3.5), TicketStatus.InProgress, priya, TimeSpan.FromMinutes(40)),
            T(dana, "Export to CSV drops rows with commas in the name",
                "Customer names like \"Smith, John\" end up split across columns in the monthly export.",
                Priority.Normal, TimeSpan.FromDays(2.6), TicketStatus.InProgress, marco, TimeSpan.FromHours(5)),
            T(sam, "Request: add dark mode to the dashboard",
                "Not urgent, but several of us work late and would appreciate it.",
                Priority.Low, TimeSpan.FromHours(12)),
            T(dana, "Invoice PDF shows wrong tax rate for Ontario",
                "HST shows as 5% instead of 13% on invoices generated since the last release.",
                Priority.High, TimeSpan.FromHours(10), TicketStatus.WaitingOnCustomer, priya, TimeSpan.FromHours(2)),
            T(sam, "Can't log in from the mobile app",
                "App says 'session expired' immediately after login. Web works fine.",
                Priority.Normal, TimeSpan.FromDays(4), TicketStatus.Resolved, marco, TimeSpan.FromHours(3), TimeSpan.FromDays(1.5)),
            T(dana, "Report scheduler sent the weekly report twice",
                "Everyone on the distribution list received two copies on Monday.",
                Priority.Normal, TimeSpan.FromDays(6), TicketStatus.Closed, priya, TimeSpan.FromHours(1), TimeSpan.FromHours(20)),
            T(sam, "Search is slow for accounts with many orders",
                "Searching orders takes 10+ seconds for our largest accounts.",
                Priority.High, TimeSpan.FromHours(26), TicketStatus.Open)
        );
        await db.SaveChangesAsync();
    }
}
