using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;

/// <summary>
/// Periodically checks SQL Server for pending 2-day and due-day bill reminders
/// and sends them via Gmail SMTP using TwoDayReminder and DueDayReminder.
/// </summary>
public class ReminderBackgroundService : BackgroundService
{
    private readonly TwoDayReminder _twoDayReminder;
    private readonly DueDayReminder _dueDayReminder;
    private readonly TimeSpan _interval = TimeSpan.FromMinutes(1);

    public ReminderBackgroundService(DatabaseConnection dbConnection, EmailSender emailSender)
    {
        _twoDayReminder = new TwoDayReminder(dbConnection, emailSender);
        _dueDayReminder = new DueDayReminder(dbConnection, emailSender);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Wait briefly so the API server finishes starting up cleanly
        await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                int twoDaySent = await _twoDayReminder.SendTwoDayAlertsAsync();
                int dueDaySent = await _dueDayReminder.SendDueDayAlertsAsync();

                if (twoDaySent > 0 || dueDaySent > 0)
                {
                    Console.WriteLine($"[REMINDERS] Sent {twoDaySent} two-day and {dueDaySent} due-day reminder email(s).");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[REMINDERS][ERROR] {ex.Message}");
            }

            try
            {
                await Task.Delay(_interval, stoppingToken);
            }
            catch (TaskCanceledException)
            {
                break;
            }
        }
    }
}
