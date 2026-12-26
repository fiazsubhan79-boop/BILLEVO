using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

// Inheritance: Reminder
public class TwoDayReminder : Reminder
{
    // Polymorphism: constructor overloading
    public TwoDayReminder() : base()
    {
        Type = "2 days before";
    }

    public TwoDayReminder(DatabaseConnection dbConnection, EmailSender mailSender)
        : base(dbConnection, mailSender)
    {
        Type = "2 days before";
    }

    // Function: send 2-day-before reminder emails
    public async Task<int> SendTwoDayAlertsAsync()
    {
        var reminderIds = new List<int>();
        var emails = new List<string>();
        var names = new List<string>();
        var amounts = new List<decimal>();
        var dueDates = new List<DateTime>();
        var subNames = new List<string>();
        var billingCycles = new List<string>();
        var statuses = new List<string>();

        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        string selectQuery = @"
            SELECT
                r.reminder_id,
                u.email,
                u.name,
                b.amount,
                b.due_date,
                ISNULL(s.name, 'Subscription / Bill') AS sub_name,
                ISNULL(s.billing_cycle, 'One-time') AS billing_cycle,
                b.status
            FROM Reminders r
            INNER JOIN Bills b ON r.bill_id = b.bill_id
            INNER JOIN Users u ON b.user_id = u.user_id
            LEFT JOIN Subscriptions s ON b.subscription_id = s.subscription_id
            WHERE r.is_sent = 0
              AND r.type = '2 days before'
              AND b.status <> 'Paid'
              AND CAST(r.reminder_date AS DATE) = CAST(GETDATE() AS DATE);";

        await using (var cmd = new SqlCommand(selectQuery, connection))
        await using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                reminderIds.Add(reader.GetInt32(0));
                emails.Add(reader.GetString(1));
                names.Add(reader.GetString(2));
                amounts.Add(reader.GetDecimal(3));
                dueDates.Add(reader.GetDateTime(4));
                subNames.Add(reader.GetString(5));
                billingCycles.Add(reader.GetString(6));
                statuses.Add(reader.GetString(7));
            }
        }

        for (int i = 0; i < reminderIds.Count; i++)
        {
            string subject = $"BILLEVO Reminder: {subNames[i]} is due in 2 days!";
            string body =
                $"Hi {names[i]},\n\n" +
                $"This is a friendly reminder that your bill is due in 2 days.\n\n" +
                $"Subscription Details:\n" +
                $"- Service: {subNames[i]}\n" +
                $"- Billing Cycle: {billingCycles[i]}\n" +
                $"- Amount: Rs. {amounts[i]:N2}\n" +
                $"- Due Date: {dueDates[i]:dd MMM yyyy} ({dueDates[i]:yyyy-MM-dd})\n" +
                $"- Status: {statuses[i]}\n\n" +
                $"Please pay it on time and mark it as paid in BILLEVO once completed.\n\n" +
                $"— BILLEVO";

            await MailSender.SendEmailAsync(emails[i], subject, body);

            string updateQuery = "UPDATE Reminders SET is_sent = 1 WHERE reminder_id = @Id;";
            await using var updateCmd = new SqlCommand(updateQuery, connection);
            updateCmd.Parameters.AddWithValue("@Id", reminderIds[i]);
            await updateCmd.ExecuteNonQueryAsync();
        }

        return reminderIds.Count;
    }
}
