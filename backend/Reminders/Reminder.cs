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

    public async Task UpdateRemindersForBillAsync(int billId, DateTime newDueDate)
    {
        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        DateTime twoDaysBefore = newDueDate.Date.AddDays(-2);
        DateTime dueDateOnly = newDueDate.Date;

        const string updateQuery = @"
            UPDATE Reminders
            SET reminder_date = CASE
                    WHEN type = '2 days before' THEN @TwoDaysBeforeDate
                    WHEN type = 'due date'      THEN @DueDate
                    ELSE reminder_date
                END,
                is_sent = 0
            WHERE bill_id = @BillId
              AND type IN ('2 days before', 'due date');";

        int updatedRows;
        await using (var updateCmd = new SqlCommand(updateQuery, connection))
        {
            updateCmd.Parameters.AddWithValue("@BillId", billId);
            updateCmd.Parameters.AddWithValue("@TwoDaysBeforeDate", twoDaysBefore);
            updateCmd.Parameters.AddWithValue("@DueDate", dueDateOnly);
            updatedRows = await updateCmd.ExecuteNonQueryAsync();
        }

        if (updatedRows == 0)
        {
            await ScheduleRemindersForBillAsync(billId, newDueDate);
        }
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
        var pending = new List<(int ReminderId, string Email, string UserName, decimal Amount, DateTime DueDate, string Type, string SubName, string BillingCycle, string Status)>();

        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string selectQuery = @"
            SELECT
                r.reminder_id,
                u.email,
                u.name,
                b.amount,
                b.due_date,
                r.type,
                ISNULL(s.name, 'Subscription / Bill') AS sub_name,
                ISNULL(s.billing_cycle, 'One-time') AS billing_cycle,
                b.status
            FROM Reminders r
            INNER JOIN Bills b ON r.bill_id = b.bill_id
            INNER JOIN Users u ON b.user_id = u.user_id
            LEFT JOIN Subscriptions s ON b.subscription_id = s.subscription_id
            WHERE r.is_sent = 0
              AND b.status <> 'Paid'
              AND CAST(r.reminder_date AS DATE) = CAST(GETDATE() AS DATE);";

        await using (var selectCmd = new SqlCommand(selectQuery, connection))
        {
            await using var reader = await selectCmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                pending.Add((
                    reader.GetInt32(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetDecimal(3),
                    reader.GetDateTime(4),
                    reader.GetString(5),
                    reader.GetString(6),
                    reader.GetString(7),
                    reader.GetString(8)
                ));
            }
        }

        int sentCount = 0;
        foreach (var item in pending)
        {
            string subject = $"BILLEVO Reminder: {item.SubName} ({item.Type})";
            string body =
                $"Hi {item.UserName},\n\n" +
                $"This is a reminder ({item.Type}) for your upcoming bill.\n\n" +
                $"Subscription Details:\n" +
                $"- Service: {item.SubName}\n" +
                $"- Billing Cycle: {item.BillingCycle}\n" +
                $"- Amount: Rs. {item.Amount:N2}\n" +
                $"- Due Date: {item.DueDate:dd MMM yyyy} ({item.DueDate:yyyy-MM-dd})\n" +
                $"- Status: {item.Status}\n\n" +
                $"Please mark it as paid in BILLEVO once completed.\n\n" +
                $"— BILLEVO";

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
