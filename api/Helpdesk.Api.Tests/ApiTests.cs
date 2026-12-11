using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Helpdesk.Api.Domain;
using Helpdesk.Api.Endpoints;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Helpdesk.Api.Tests;

/// <summary>Spins up the real app against a throwaway SQLite file and a fake clock.</summary>
public class HelpdeskFactory : WebApplicationFactory<Program>
{
    /// <summary>High by default so tests can log in freely; the rate-limit test lowers it.</summary>
    public int LoginsPerMinute { get; init; } = 1000;

    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "helpdesk-tests-" + Guid.NewGuid());

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("DataDir", _dir);
        builder.UseSetting("Demo:ResetEveryHours", "1000");
        builder.UseSetting("RateLimit:LoginsPerMinute", LoginsPerMinute.ToString());
        builder.ConfigureServices(s => s.AddSingleton<TimeProvider>(Clock));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { Directory.Delete(_dir, true); } catch { /* best effort */ }
    }
}

public class ApiTests(HelpdeskFactory factory) : IClassFixture<HelpdeskFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private async Task<HttpClient> As(Role role)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        (await client.PostAsync($"/api/auth/demo/{role}", null)).EnsureSuccessStatusCode();
        return client;
    }

    [Fact]
    public async Task Health_is_public()
    {
        var res = await factory.CreateClient().GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task Tickets_require_login()
    {
        var res = await factory.CreateClient().GetAsync("/api/tickets");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_is_rejected()
    {
        var res = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest("agent@demo.helpdesk", "nope"));
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Requester_only_sees_own_tickets_and_no_internal_notes()
    {
        var agent = await As(Role.Agent);
        var requester = await As(Role.Requester);
        var me = await requester.GetFromJsonAsync<UserDto>("/api/auth/me", Json);

        var created = await (await requester.PostAsJsonAsync("/api/tickets",
            new CreateTicketRequest("Printer on fire", "Literally.", Priority.Urgent), Json)).Content.ReadFromJsonAsync<TicketSummaryDto>(Json);
        await agent.PostAsJsonAsync($"/api/tickets/{created!.Id}/comments", new CommentRequest("Probably the toner", IsInternal: true), Json);
        await agent.PostAsJsonAsync($"/api/tickets/{created.Id}/comments", new CommentRequest("On our way"), Json);

        var mine = await requester.GetFromJsonAsync<List<TicketSummaryDto>>("/api/tickets?queue=all", Json);
        Assert.All(mine!, t => Assert.Equal(me!.Id, t.Requester.Id));

        var detail = await requester.GetFromJsonAsync<TicketDetailDto>($"/api/tickets/{created.Id}", Json);
        Assert.Single(detail!.Comments);
        Assert.False(detail.Comments[0].IsInternal);
        Assert.Null(detail.Audit); // audit log is staff-only

        var staffView = await agent.GetFromJsonAsync<TicketDetailDto>($"/api/tickets/{created.Id}", Json);
        Assert.Equal(2, staffView!.Comments.Count);
    }

    [Fact]
    public async Task Requester_cannot_see_someone_elses_ticket_or_reassign()
    {
        var agent = await As(Role.Agent);
        var all = await agent.GetFromJsonAsync<List<TicketSummaryDto>>("/api/tickets?queue=all", Json);
        var requester = await As(Role.Requester);
        var me = await requester.GetFromJsonAsync<UserDto>("/api/auth/me", Json);
        var other = all!.First(t => t.Requester.Id != me!.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await requester.GetAsync($"/api/tickets/{other.Id}")).StatusCode);

        var own = all!.First(t => t.Requester.Id == me!.Id);
        var res = await requester.PatchAsJsonAsync($"/api/tickets/{own.Id}", new UpdateTicketRequest(null, Priority.Urgent, null), Json);
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task First_public_reply_meets_first_response_and_changes_are_audited()
    {
        var requester = await As(Role.Requester);
        var agent = await As(Role.Agent);
        var me = await agent.GetFromJsonAsync<UserDto>("/api/auth/me", Json);

        var t = await (await requester.PostAsJsonAsync("/api/tickets",
            new CreateTicketRequest("VPN down", "Can't connect", Priority.High), Json)).Content.ReadFromJsonAsync<TicketSummaryDto>(Json);

        factory.Clock.Advance(TimeSpan.FromMinutes(30));
        await agent.PatchAsJsonAsync($"/api/tickets/{t!.Id}", new UpdateTicketRequest(null, null, me!.Id), Json);
        await agent.PostAsJsonAsync($"/api/tickets/{t.Id}/comments", new CommentRequest("Restarting the gateway"), Json);

        var detail = await agent.GetFromJsonAsync<TicketDetailDto>($"/api/tickets/{t.Id}", Json);
        Assert.Equal(SlaState.Met, detail!.Ticket.Sla.FirstResponse);
        Assert.Equal(TicketStatus.InProgress, detail.Ticket.Status); // assigning starts work
        var actions = detail.Audit!.Select(a => a.Action).ToList();
        Assert.Contains("created", actions);
        Assert.Contains("assigned", actions);
        Assert.Contains("first response", actions);
    }

    [Fact]
    public async Task Cannot_assign_to_a_requester()
    {
        var agent = await As(Role.Agent);
        var requester = await As(Role.Requester);
        var r = await requester.GetFromJsonAsync<UserDto>("/api/auth/me", Json);
        var ticket = (await agent.GetFromJsonAsync<List<TicketSummaryDto>>("/api/tickets", Json))!.First();
        var res = await agent.PatchAsJsonAsync($"/api/tickets/{ticket.Id}", new UpdateTicketRequest(null, null, r!.Id), Json);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Only_admins_can_change_roles()
    {
        var agent = await As(Role.Agent);
        var admin = await As(Role.Admin);
        var users = await admin.GetFromJsonAsync<List<UserDto>>("/api/users", Json);
        var target = users!.First(u => u.Role == Role.Requester);

        Assert.Equal(HttpStatusCode.Forbidden, (await agent.PatchAsJsonAsync($"/api/users/{target.Id}/role", new RoleRequest(Role.Agent), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsJsonAsync($"/api/users/{target.Id}/role", new RoleRequest(Role.Requester), Json)).StatusCode);
    }

    [Fact]
    public async Task Validation_errors_are_problem_details()
    {
        var requester = await As(Role.Requester);
        var res = await requester.PostAsJsonAsync("/api/tickets", new CreateTicketRequest("", ""), Json);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
    }
}

public class RateLimitTests
{
    [Fact]
    public async Task Login_is_rate_limited()
    {
        await using var factory = new HelpdeskFactory { LoginsPerMinute = 10 };
        var client = factory.CreateClient();
        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 12; i++)
            codes.Add((await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("x@y.z", "nope"))).StatusCode);
        Assert.Contains(HttpStatusCode.TooManyRequests, codes);
    }
}
