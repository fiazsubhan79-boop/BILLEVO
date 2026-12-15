using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

// Inheritance: DueDayReminder inherits DbConnection, MailSender, and properties from Reminder
public class DueDayReminder : Reminder
{
    // Default constructor: : base() calls Reminder's constructor, then sets Type to "due date"
    public DueDayReminder() : base()
    {
        Type = "due date";
    }

    // Parameterized constructor: passes shared DB connection and email sender to parent Reminder
    public DueDayReminder(DatabaseConnection dbConnection, EmailSender mailSender)
        : base(dbConnection, mailSender)
    {
        Type = "due date";
    }

    // async/await = runs database & email work without blocking; returns count of emails sent
    public async Task<int> SendDueDayAlertsAsync()
    {
        var reminderIds = new List<int>();
        var emails = new List<string>();
        var names = new List<string>();
        var amounts = new List<decimal>();
        var dueDates = new List<DateTime>();

        // await using = automatically closes the SQL connection when this method finishes
        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        // Step 1: Get all unpaid bills whose due-date reminder is today and not sent yet
        string selectQuery = @"
            SELECT r.reminder_id, u.email, u.name, b.amount, b.due_date
            FROM Reminders r
            INNER JOIN Bills b ON r.bill_id = b.bill_id
            INNER JOIN Users u ON b.user_id = u.user_id
            WHERE r.is_sent = 0
              AND r.type = 'due date'
              AND b.status = 'Unpaid'
              AND CAST(r.reminder_date AS DATE) <= CAST(GETDATE() AS DATE);";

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
            }
        }

        // Step 2: Send an email for each reminder and mark it as sent (is_sent = 1)
        for (int i = 0; i < reminderIds.Count; i++)
        {
            string subject = "BILLEVO Reminder: Your bill is due today!";
            string body = $"Hi {names[i]},\n\nYour bill of {amounts[i]:F2} is due today ({dueDates[i]:yyyy-MM-dd}).\nPlease pay it on time.\n\n— BILLEVO";

            await MailSender.SendEmailAsync(emails[i], subject, body);

            string updateQuery = "UPDATE Reminders SET is_sent = 1 WHERE reminder_id = @Id;";
            await using var updateCmd = new SqlCommand(updateQuery, connection);
            updateCmd.Parameters.AddWithValue("@Id", reminderIds[i]);
            await updateCmd.ExecuteNonQueryAsync();
        }

        return reminderIds.Count;
    }
}
