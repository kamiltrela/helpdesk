namespace Helpdesk.Api.Domain;

public enum SlaState { OnTrack, AtRisk, Breached, Met, Paused }

public record SlaTargets(TimeSpan FirstResponse, TimeSpan Resolution);

public record SlaSnapshot(SlaState FirstResponse, SlaState Resolution, DateTimeOffset FirstResponseDueAt, DateTimeOffset ResolutionDueAt);

/// <summary>
/// Service-level targets per priority, measured in calendar time.
/// Pure logic: everything time-dependent takes "now" as an argument so it can be unit tested.
/// </summary>
public static class SlaPolicy
{
    /// <summary>A target is "at risk" once less than this share of its window remains.</summary>
    public const double AtRiskThreshold = 0.25;

    public static SlaTargets For(Priority p) => p switch
    {
        Priority.Urgent => new(TimeSpan.FromHours(1), TimeSpan.FromHours(4)),
        Priority.High => new(TimeSpan.FromHours(4), TimeSpan.FromHours(24)),
        Priority.Normal => new(TimeSpan.FromHours(8), TimeSpan.FromDays(3)),
        Priority.Low => new(TimeSpan.FromHours(24), TimeSpan.FromDays(5)),
        _ => throw new ArgumentOutOfRangeException(nameof(p)),
    };

    public static void Start(Ticket t)
    {
        var targets = For(t.Priority);
        t.FirstResponseDueAt = t.CreatedAt + targets.FirstResponse;
        t.ResolutionDueAt = t.CreatedAt + targets.Resolution;
    }

    /// <summary>
    /// Recalculate due dates from the original creation time after a priority change,
    /// keeping any time already credited for waiting on the customer.
    /// </summary>
    public static void Reprioritise(Ticket t, Priority oldPriority)
    {
        var credited = t.ResolutionDueAt - (t.CreatedAt + For(oldPriority).Resolution);
        var targets = For(t.Priority);
        t.FirstResponseDueAt = t.CreatedAt + targets.FirstResponse;
        t.ResolutionDueAt = t.CreatedAt + targets.Resolution + (credited > TimeSpan.Zero ? credited : TimeSpan.Zero);
    }

    /// <summary>Apply SLA side effects of a status change: pause/resume the clock and stamp resolution.</summary>
    public static void OnStatusChange(Ticket t, TicketStatus from, TicketStatus to, DateTimeOffset now)
    {
        if (to == TicketStatus.WaitingOnCustomer && t.SlaPausedAt is null)
            t.SlaPausedAt = now;

        if (from == TicketStatus.WaitingOnCustomer && to != TicketStatus.WaitingOnCustomer && t.SlaPausedAt is { } pausedAt)
        {
            t.ResolutionDueAt += now - pausedAt; // the customer's time doesn't count against us
            t.SlaPausedAt = null;
        }

        if (to is TicketStatus.Resolved or TicketStatus.Closed)
            t.ResolvedAt ??= now;
        else if (from is TicketStatus.Resolved or TicketStatus.Closed)
            t.ResolvedAt = null; // reopened
    }

    public static SlaSnapshot Evaluate(Ticket t, DateTimeOffset now)
    {
        var targets = For(t.Priority);
        var first = State(t.CreatedAt, t.FirstResponseDueAt, t.FirstRespondedAt, now);

        // While paused, the clock stopped when the pause began.
        var resolution = t.SlaPausedAt is { } pausedAt && t.ResolvedAt is null
            ? (pausedAt > t.ResolutionDueAt ? SlaState.Breached : SlaState.Paused)
            : State(t.ResolutionDueAt - targets.Resolution, t.ResolutionDueAt, t.ResolvedAt, now);

        return new(first, resolution, t.FirstResponseDueAt, t.ResolutionDueAt);
    }

    private static SlaState State(DateTimeOffset start, DateTimeOffset due, DateTimeOffset? doneAt, DateTimeOffset now)
    {
        if (doneAt is { } done) return done <= due ? SlaState.Met : SlaState.Breached;
        if (now > due) return SlaState.Breached;
        var window = due - start;
        var remaining = due - now;
        return window > TimeSpan.Zero && remaining.TotalSeconds / window.TotalSeconds < AtRiskThreshold
            ? SlaState.AtRisk
            : SlaState.OnTrack;
    }
}
