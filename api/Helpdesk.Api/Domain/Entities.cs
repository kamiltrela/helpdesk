namespace Helpdesk.Api.Domain;

public enum Role { Requester, Agent, Admin }

public enum Priority { Low, Normal, High, Urgent }

public enum TicketStatus { Open, InProgress, WaitingOnCustomer, Resolved, Closed }

public class User
{
    public int Id { get; set; }
    public required string Email { get; set; }
    public required string Name { get; set; }
    public Role Role { get; set; }
    public string PasswordHash { get; set; } = "";
    public bool IsDemo { get; set; }
}

public class Ticket
{
    public int Id { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public Priority Priority { get; set; } = Priority.Normal;
    public TicketStatus Status { get; set; } = TicketStatus.Open;

    public int RequesterId { get; set; }
    public User Requester { get; set; } = null!;
    public int? AssigneeId { get; set; }
    public User? Assignee { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // SLA
    public DateTimeOffset FirstResponseDueAt { get; set; }
    public DateTimeOffset ResolutionDueAt { get; set; }
    public DateTimeOffset? FirstRespondedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    /// <summary>Set while the ticket waits on the customer; the resolution clock is paused.</summary>
    public DateTimeOffset? SlaPausedAt { get; set; }

    public List<Comment> Comments { get; set; } = [];
    public List<AuditEntry> Audit { get; set; } = [];
}

public class Comment
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public int AuthorId { get; set; }
    public User Author { get; set; } = null!;
    public required string Body { get; set; }
    /// <summary>Internal notes are visible to agents and admins only.</summary>
    public bool IsInternal { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Append-only record of every change to a ticket.</summary>
public class AuditEntry
{
    public long Id { get; set; }
    public int TicketId { get; set; }
    public int ActorId { get; set; }
    public User Actor { get; set; } = null!;
    public required string Action { get; set; }
    public string? Field { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public DateTimeOffset At { get; set; }
}
