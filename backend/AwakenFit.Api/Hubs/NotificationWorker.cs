using AwakenFit.Application.Notifications;

namespace AwakenFit.Api.Hubs;

/// <summary>
/// Runs scheduled notifications and the Stage 10 competition jobs every few minutes and delivers waiting push copies every 30 seconds. On the free hosting plan
/// the server sleeps when idle; jobs catch up (within their window) when it wakes.
/// </summary>
public sealed class NotificationWorker(IServiceScopeFactory scopes, IConfiguration config, ILogger<NotificationWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!config.GetValue("Notifications:WorkerEnabled", true)) return;
        var scheduleEvery = TimeSpan.FromMinutes(config.GetValue("Notifications:ScheduleMinutes", 5));
        var lastSchedule = DateTimeOffset.MinValue;
        // Let startup (migrations, seed) finish first.
        await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var jobs = scope.ServiceProvider.GetRequiredService<INotificationJobs>();
                if (DateTimeOffset.UtcNow - lastSchedule >= scheduleEvery)
                {
                    lastSchedule = DateTimeOffset.UtcNow;
                    var sent = await jobs.RunScheduledAsync(stoppingToken);
                    if (sent > 0) log.LogInformation("Scheduled notifications sent: {Count}", sent);
                    // Stage 10 — world boss announcements, raids / bosses / challenges that ran out of time, stale tags.
                    var competition = scope.ServiceProvider.GetRequiredService<AwakenFit.Application.Competition.ICompetitionTracker>();
                    var closed = await competition.RunDueAsync(stoppingToken);
                    if (closed > 0) log.LogInformation("Competition jobs done: {Count}", closed);
                }
                await jobs.DispatchPushAsync(stoppingToken);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogError(e, "Notification worker failed");
            }
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
    }
}
