using Helpdesk.Api.Domain;
using Microsoft.Extensions.Time.Testing;

namespace Helpdesk.Api.Tests;

public class SlaPolicyTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private static Ticket NewTicket(Priority p = Priority.High)
    {
        var t = new Ticket { Title = "t", Description = "d", Priority = p, CreatedAt = T0, UpdatedAt = T0 };
        SlaPolicy.Start(t);
        return t;
    }

    [Theory]
    [InlineData(Priority.Urgent, 1, 4)]
    [InlineData(Priority.High, 4, 24)]
    [InlineData(Priority.Normal, 8, 72)]
    [InlineData(Priority.Low, 24, 120)]
    public void Start_sets_due_dates_from_priority(Priority p, int firstHours, int resolveHours)
    {
        var t = NewTicket(p);
        Assert.Equal(T0.AddHours(firstHours), t.FirstResponseDueAt);
        Assert.Equal(T0.AddHours(resolveHours), t.ResolutionDueAt);
    }

    [Fact]
    public void On_track_then_at_risk_then_breached()
    {
        var t = NewTicket(Priority.High); // first response due in 4h
        Assert.Equal(SlaState.OnTrack, SlaPolicy.Evaluate(t, T0.AddHours(2)).FirstResponse);
        Assert.Equal(SlaState.AtRisk, SlaPolicy.Evaluate(t, T0.AddHours(3.5)).FirstResponse);
        Assert.Equal(SlaState.Breached, SlaPolicy.Evaluate(t, T0.AddHours(5)).FirstResponse);
    }

    [Fact]
    public void Responding_in_time_is_met_even_after_the_deadline_passes()
    {
        var t = NewTicket();
        t.FirstRespondedAt = T0.AddHours(1);
        Assert.Equal(SlaState.Met, SlaPolicy.Evaluate(t, T0.AddDays(10)).FirstResponse);
    }

    [Fact]
    public void Late_response_stays_breached()
    {
        var t = NewTicket();
        t.FirstRespondedAt = T0.AddHours(5);
        Assert.Equal(SlaState.Breached, SlaPolicy.Evaluate(t, T0.AddHours(6)).FirstResponse);
    }

    [Fact]
    public void Waiting_on_customer_pauses_the_resolution_clock()
    {
        var t = NewTicket(Priority.High); // resolution due at T0+24h
        SlaPolicy.OnStatusChange(t, TicketStatus.InProgress, TicketStatus.WaitingOnCustomer, T0.AddHours(10));
        Assert.Equal(SlaState.Paused, SlaPolicy.Evaluate(t, T0.AddHours(30)).Resolution);

        // Customer replies 20h later: deadline moves out by 20h.
        SlaPolicy.OnStatusChange(t, TicketStatus.WaitingOnCustomer, TicketStatus.InProgress, T0.AddHours(30));
        Assert.Equal(T0.AddHours(44), t.ResolutionDueAt);
        Assert.Null(t.SlaPausedAt);
        Assert.Equal(SlaState.OnTrack, SlaPolicy.Evaluate(t, T0.AddHours(31)).Resolution);
    }

    [Fact]
    public void Already_breached_tickets_stay_breached_while_paused()
    {
        var t = NewTicket(Priority.Urgent); // resolution due T0+4h
        SlaPolicy.OnStatusChange(t, TicketStatus.InProgress, TicketStatus.WaitingOnCustomer, T0.AddHours(5));
        Assert.Equal(SlaState.Breached, SlaPolicy.Evaluate(t, T0.AddHours(6)).Resolution);
    }

    [Fact]
    public void Resolving_stamps_time_and_reopening_clears_it()
    {
        var t = NewTicket();
        SlaPolicy.OnStatusChange(t, TicketStatus.InProgress, TicketStatus.Resolved, T0.AddHours(3));
        Assert.Equal(T0.AddHours(3), t.ResolvedAt);
        Assert.Equal(SlaState.Met, SlaPolicy.Evaluate(t, T0.AddDays(3)).Resolution);

        SlaPolicy.OnStatusChange(t, TicketStatus.Resolved, TicketStatus.Open, T0.AddHours(5));
        Assert.Null(t.ResolvedAt);
    }

    [Fact]
    public void Reprioritising_recalculates_from_creation_and_keeps_paused_credit()
    {
        var t = NewTicket(Priority.Normal); // resolution T0+72h
        t.ResolutionDueAt = t.ResolutionDueAt.AddHours(5); // 5h credited for waiting on customer
        t.Priority = Priority.Urgent;
        SlaPolicy.Reprioritise(t, Priority.Normal);
        Assert.Equal(T0.AddHours(1), t.FirstResponseDueAt);
        Assert.Equal(T0.AddHours(4 + 5), t.ResolutionDueAt);
    }
}
