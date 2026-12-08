using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

/// <summary>
/// Represents a bill reminder and handles scheduling and sending email notifications.
/// </summary>
public class Reminder
{
    public int ReminderId { get; set; }
    public int BillId { get; set; }
    public DateTime ReminderDate { get; set; }
    public string Type { get; set; } = string.Empty;
    public bool IsSent { get; set; }

    public DatabaseConnection DbConnection { get; set; }
    public EmailSender MailSender { get; set; }

    public Reminder()
    {
        DbConnection = new DatabaseConnection();
        MailSender = new EmailSender();
    }

    public Reminder(DatabaseConnection dbConnection, EmailSender mailSender)
    {
        DbConnection = dbConnection;
        MailSender = mailSender;
    }

    public async Task ScheduleRemindersForBillAsync(int billId, DateTime dueDate)
    {
        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string query = @"
            INSERT INTO Reminders (bill_id, reminder_date, type, is_sent)
            VALUES (@BillId, @TwoDaysBeforeDate, '2 days before', 0),
                   (@BillId, @DueDate, 'due date', 0);";

        await using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@BillId", billId);
        cmd.Parameters.AddWithValue("@TwoDaysBeforeDate", dueDate.Date.AddDays(-2));
        cmd.Parameters.AddWithValue("@DueDate", dueDate.Date);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<List<Reminder>> GetRemindersByBillAsync(int billId)
    {
        var reminders = new List<Reminder>();

        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string query = @"
            SELECT reminder_id, bill_id, reminder_date, type, is_sent
            FROM Reminders
            WHERE bill_id = @BillId
            ORDER BY reminder_date ASC;";

        await using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@BillId", billId);

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            reminders.Add(new Reminder
            {
                ReminderId = reader.GetInt32(0),
                BillId = reader.GetInt32(1),
                ReminderDate = reader.GetDateTime(2),
                Type = reader.GetString(3),
                IsSent = reader.GetBoolean(4)
            });
        }

        return reminders;
    }

    public async Task<int> SendDueRemindersAsync()
    {
        var pending = new List<(int ReminderId, string Email, string UserName, decimal Amount, DateTime DueDate, string Type)>();

        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string selectQuery = @"
            SELECT r.reminder_id, u.email, u.name, b.amount, b.due_date, r.type
            FROM Reminders r
            INNER JOIN Bills b ON r.bill_id = b.bill_id
            INNER JOIN Users u ON b.user_id = u.user_id
            WHERE r.is_sent = 0
              AND b.status = 'Unpaid'
              AND r.reminder_date <= @Now;";

        await using (var selectCmd = new SqlCommand(selectQuery, connection))
        {
            selectCmd.Parameters.AddWithValue("@Now", DateTime.Now);
            await using var reader = await selectCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                pending.Add((
                    reader.GetInt32(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetDecimal(3),
                    reader.GetDateTime(4),
                    reader.GetString(5)
                ));
            }
        }

        int sentCount = 0;
        foreach (var item in pending)
        {
            string subject = $"BILLEVO Bill Reminder ({item.Type})";
            string body = $"Hello {item.UserName},\n\nThis is a reminder ({item.Type}) for your unpaid bill of {item.Amount:C} due on {item.DueDate:yyyy-MM-dd}.\n\nPlease mark it as paid in BILLEVO once completed.";

            await MailSender.SendEmailAsync(item.Email, subject, body);

            const string markSentQuery = "UPDATE Reminders SET is_sent = 1 WHERE reminder_id = @ReminderId;";
            await using var updateCmd = new SqlCommand(markSentQuery, connection);
            updateCmd.Parameters.AddWithValue("@ReminderId", item.ReminderId);
            await updateCmd.ExecuteNonQueryAsync();

            sentCount++;
        }

        return sentCount;
    }
}
