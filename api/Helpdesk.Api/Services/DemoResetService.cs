using Helpdesk.Api.Data;

namespace Helpdesk.Api.Services;

/// <summary>In demo mode, wipe and re-seed the database every few hours so the public demo stays tidy.</summary>
public class DemoResetService(IServiceScopeFactory scopes, IConfiguration config, TimeProvider clock, ILogger<DemoResetService> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        var hours = config.GetValue("Demo:ResetEveryHours", 6);
        using var timer = new PeriodicTimer(TimeSpan.FromHours(hours), clock);
        while (await timer.WaitForNextTickAsync(stop))
        {
            using var scope = scopes.CreateScope();
            await Seeder.Reset(scope.ServiceProvider.GetRequiredService<HelpdeskDb>(), clock);
            log.LogInformation("Demo data reset");
        }
    }
}
