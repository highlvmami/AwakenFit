using AwakenFit.Application.Notifications;

namespace AwakenFit.Api.Hubs;

/// <summary>
/// Runs scheduled notifications, the Stage 10 competition jobs, Stage 13 admin jobs (announcements, bulk grants) every few minutes and delivers waiting push copies every 30 seconds. On the free hosting plan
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
                    // Stage 14 — G8 accounts whose deletion grace period is over.
                    var deleted = await scope.ServiceProvider.GetRequiredService<AwakenFit.Application.Auth.IAccountDeletionJobs>().RunDueAsync(stoppingToken);
                    if (deleted > 0) log.LogInformation("Accounts deleted: {Count}", deleted);
                }
                // Stage 13 — announcements (P1) and bulk grants walk their users in batches, every loop so big audiences finish quickly.
                var adminJobs = scope.ServiceProvider.GetRequiredService<AwakenFit.Application.Admin.IAdminJobs>();
                var handled = await adminJobs.RunDueAsync(stoppingToken);
                if (handled > 0) log.LogInformation("Admin jobs handled {Count} users", handled);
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
