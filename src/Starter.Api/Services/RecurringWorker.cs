using Starter.Api.Services.Interfaces;

namespace Starter.Api.Services;

public sealed class RecurringWorker(IServiceScopeFactory scopes, IConfiguration config, RecurringClock clock,
    ILogger<RecurringWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!config.GetValue("RecurringTasks:Enabled", true)) return;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(20));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IIssueService>()
                    .GenerateRecurringTasksAsync(clock.Today, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception ex) { logger.LogError(ex, "Recurring issue generation failed."); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
