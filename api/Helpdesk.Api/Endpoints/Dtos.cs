using Helpdesk.Api.Domain;

namespace Helpdesk.Api.Endpoints;

public record UserDto(int Id, string Name, string Email, Role Role, bool IsDemo)
{
    public static UserDto From(User u) => new(u.Id, u.Name, u.Email, u.Role, u.IsDemo);
}

public record PersonDto(int Id, string Name);

public record SlaDto(SlaState FirstResponse, SlaState Resolution, DateTimeOffset FirstResponseDueAt, DateTimeOffset ResolutionDueAt);

public record TicketSummaryDto(int Id, string Title, Priority Priority, TicketStatus Status, PersonDto Requester,
    PersonDto? Assignee, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, SlaDto Sla);

public record CommentDto(int Id, PersonDto Author, string Body, bool IsInternal, DateTimeOffset CreatedAt);

public record AuditDto(long Id, PersonDto Actor, string Action, string? Field, string? OldValue, string? NewValue, DateTimeOffset At);

public record TicketDetailDto(TicketSummaryDto Ticket, string Description, List<CommentDto> Comments, List<AuditDto>? Audit);

public record LoginRequest(string Email, string Password);
public record CreateTicketRequest(string Title, string Description, Priority Priority = Priority.Normal);
public record UpdateTicketRequest(TicketStatus? Status, Priority? Priority, int? AssigneeId, bool Unassign = false);
public record CommentRequest(string Body, bool IsInternal = false);
public record RoleRequest(Role Role);

public static class Map
{
    public static PersonDto Person(User u) => new(u.Id, u.Name);

    public static TicketSummaryDto Summary(Ticket t, DateTimeOffset now)
    {
        var s = SlaPolicy.Evaluate(t, now);
        return new(t.Id, t.Title, t.Priority, t.Status, Person(t.Requester), t.Assignee is null ? null : Person(t.Assignee),
            t.CreatedAt, t.UpdatedAt, new(s.FirstResponse, s.Resolution, s.FirstResponseDueAt, s.ResolutionDueAt));
    }
}
