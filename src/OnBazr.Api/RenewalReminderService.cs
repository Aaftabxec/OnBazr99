using OnBazr.Application.Businesses;

namespace OnBazr.Api;

/// <summary>
/// Looks for shops whose year is running out and emails their owners. It checks a few times a day, so it still works
/// when the app restarts often (such as on a free plan that sleeps). What was already sent is remembered in the database.
/// </summary>
public sealed class RenewalReminderService(IServiceScopeFactory scopes, ILogger<RenewalReminderService> log) : BackgroundService
{
    private static readonly TimeSpan FirstDelay = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan Every = TimeSpan.FromHours(6);

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        try { await Task.Delay(FirstDelay, stop); } catch (OperationCanceledException) { return; }
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var sent = await scope.ServiceProvider.GetRequiredService<SendRenewalRemindersHandler>().HandleAsync(stop);
                if (sent > 0) log.LogInformation("Sent {Count} renewal reminder(s).", sent);
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex) { log.LogError(ex, "Renewal reminders failed; will try again later."); }

            try { await Task.Delay(Every, stop); } catch (OperationCanceledException) { return; }
        }
    }
}
