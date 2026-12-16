using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

/// <summary>
/// Periodically checks for due bill reminders and dispatches reminder emails in the background.
/// </summary>
public class ReminderBackgroundService : BackgroundService
{
    private static readonly TimeSpan StartupDelay = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(30);

    private readonly Reminder _reminderService;
    private readonly ILogger<ReminderBackgroundService> _logger;

    public ReminderBackgroundService(Reminder reminderService, ILogger<ReminderBackgroundService> logger)
    {
        _reminderService = reminderService;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(StartupDelay, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            await RunReminderCheckAsync();

            try
            {
                await Task.Delay(CheckInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    public async Task<int> RunReminderCheckAsync()
    {
        try
        {
            int sentCount = await _reminderService.SendDueRemindersAsync();
            if (sentCount > 0)
            {
                _logger.LogInformation("[REMINDER SERVICE] Sent {Count} due reminder email(s).", sentCount);
            }
            return sentCount;
        }
        catch (Exception ex)
        {
            // Keep background worker alive even if SQL Server is offline or SMTP fails transiently
            _logger.LogWarning("[REMINDER SERVICE] Reminder check skipped/failed: {Message}", ex.Message);
            return 0;
        }
    }
}
