using KindergartenManager.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace KindergartenManager.Api.Services;

/// <summary>
/// Runs in the background while the server is up: every half hour it sends a reminder
/// email to parents whose visit to the kindergarten is tomorrow (once per visit time).
/// </summary>
public class VisitReminders(IServiceScopeFactory scopes, ILogger<VisitReminders> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(30));
        do
        {
            try
            {
                await SendDueAsync(stopping);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogError(e, "Sending visit reminders failed; trying again later.");
            }
        }
        while (await timer.WaitForNextTickAsync(stopping));
    }

    private async Task SendDueAsync(CancellationToken stopping)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var forms = scope.ServiceProvider.GetRequiredService<RegistrationForms>();

        var tomorrow = DateTime.Today.AddDays(1);
        var due = await db.Inquiries.AsTracking().Include(i => i.Kindergarten)
            .Where(i => i.Status == "VisitScheduled" && i.VisitReminderSentAt == null && i.Email != null
                        && i.VisitAt >= tomorrow && i.VisitAt < tomorrow.AddDays(1))
            .ToListAsync(stopping);

        foreach (var inquiry in due)
        {
            await forms.SendVisitReminderAsync(inquiry);
            inquiry.VisitReminderSentAt = DateTime.Now;
            await db.SaveChangesAsync(stopping);   // one by one: a failure does not resend the ones before
        }
    }
}
