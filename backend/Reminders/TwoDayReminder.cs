using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

// Inheritance: TwoDayReminder inherits DbConnection, MailSender, and properties from Reminder
public class TwoDayReminder : Reminder
{
    // Default constructor: : base() calls Reminder's constructor, then sets Type to "2 days before"
    public TwoDayReminder() : base()
    {
        Type = "2 days before";
    }

    // Parameterized constructor: passes shared DB connection and email sender to parent Reminder
    public TwoDayReminder(DatabaseConnection dbConnection, EmailSender mailSender)
        : base(dbConnection, mailSender)
    {
        Type = "2 days before";
    }

    // async/await = runs database and email work without freezing the server; returns emails sent
    public async Task<int> SendTwoDayAlertsAsync()
    {
        // Lists to store details of all pending 2-day reminders fetched from SQL Server
        var reminderIds = new List<int>();
        var emails = new List<string>();
        var names = new List<string>();
        var amounts = new List<decimal>();
        var dueDates = new List<DateTime>();
        var subNames = new List<string>();
        var billingCycles = new List<string>();
        var statuses = new List<string>();

        // await using = automatically closes the SQL connection when this method finishes
        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        // Step 1: Find all unpaid bills whose '2 days before' reminder is due today and not sent yet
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

        // Read all matching rows into our lists before closing the SqlDataReader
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

        // Step 2: Send a 2-day advance email for each reminder and mark it as sent (is_sent = 1)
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

            // Send email using the inherited MailSender property
            await MailSender.SendEmailAsync(emails[i], subject, body);

            // Update the database so the same reminder is not sent again
            string updateQuery = "UPDATE Reminders SET is_sent = 1 WHERE reminder_id = @Id;";
            await using var updateCmd = new SqlCommand(updateQuery, connection);
            updateCmd.Parameters.AddWithValue("@Id", reminderIds[i]);
            await updateCmd.ExecuteNonQueryAsync();
        }

        // Return total number of 2-day reminder emails sent
        return reminderIds.Count;
    }
}
