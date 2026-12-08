using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

/// <summary>
/// Creates and manages bills and records bill payments.
/// </summary>
public class BillManager
{
    public DatabaseConnection DbConnection { get; set; }
    public Reminder ReminderService { get; set; }

    public BillManager()
    {
        DbConnection = new DatabaseConnection();
        ReminderService = new Reminder(DbConnection, new EmailSender());
    }

    public BillManager(DatabaseConnection dbConnection, Reminder reminderService)
    {
        DbConnection = dbConnection;
        ReminderService = reminderService;
    }

    public async Task<int> CreateBillAsync(Bill bill)
    {
        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string query = @"
            INSERT INTO Bills (user_id, subscription_id, amount, due_date, status)
            OUTPUT INSERTED.bill_id
            VALUES (@UserId, @SubscriptionId, @Amount, @DueDate, @Status);";

        await using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@UserId", bill.UserId);
        cmd.Parameters.AddWithValue("@SubscriptionId", (object?)bill.SubscriptionId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Amount", bill.Amount);
        cmd.Parameters.AddWithValue("@DueDate", bill.DueDate.Date);
        cmd.Parameters.AddWithValue("@Status", bill.Status);

        int billId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
        bill.BillId = billId;

        await ReminderService.ScheduleRemindersForBillAsync(billId, bill.DueDate);
        return billId;
    }

    public async Task<int> CreateBillForSubscriptionAsync(Subscription subscription)
    {
        var bill = new Bill
        {
            UserId = subscription.UserId,
            SubscriptionId = subscription.SubscriptionId,
            Amount = subscription.Amount,
            DueDate = subscription.DueDate,
            Status = "Unpaid"
        };

        return await CreateBillAsync(bill);
    }

    public async Task<List<Bill>> GetBillsByUserAsync(int userId)
    {
        var bills = new List<Bill>();

        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string query = @"
            SELECT bill_id, user_id, subscription_id, amount, due_date, status
            FROM Bills
            WHERE user_id = @UserId
            ORDER BY due_date ASC;";

        await using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@UserId", userId);

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            bills.Add(new Bill
            {
                BillId = reader.GetInt32(0),
                UserId = reader.GetInt32(1),
                SubscriptionId = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                Amount = reader.GetDecimal(3),
                DueDate = reader.GetDateTime(4),
                Status = reader.GetString(5)
            });
        }

        return bills;
    }

    public async Task<List<Bill>> GetUnpaidBillsByUserAsync(int userId)
    {
        var allBills = await GetBillsByUserAsync(userId);
        return allBills.FindAll(b => b.Status.Equals("Unpaid", StringComparison.OrdinalIgnoreCase));
    }

    public async Task<Payment?> MarkBillAsPaidAsync(int billId)
    {
        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string selectQuery = "SELECT amount, status FROM Bills WHERE bill_id = @BillId;";
        decimal amount;
        string status;

        await using (var selectCmd = new SqlCommand(selectQuery, connection))
        {
            selectCmd.Parameters.AddWithValue("@BillId", billId);
            await using var reader = await selectCmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                return null;
            }

            amount = reader.GetDecimal(0);
            status = reader.GetString(1);
        }

        if (status.Equals("Paid", StringComparison.OrdinalIgnoreCase))
        {
            return await GetPaymentByBillIdAsync(billId);
        }

        const string updateBillQuery = "UPDATE Bills SET status = 'Paid' WHERE bill_id = @BillId;";
        await using (var updateCmd = new SqlCommand(updateBillQuery, connection))
        {
            updateCmd.Parameters.AddWithValue("@BillId", billId);
            await updateCmd.ExecuteNonQueryAsync();
        }

        DateTime paymentDate = DateTime.Now;
        const string insertPaymentQuery = @"
            INSERT INTO Payments (bill_id, payment_date, amount)
            OUTPUT INSERTED.payment_id
            VALUES (@BillId, @PaymentDate, @Amount);";

        int paymentId;
        await using (var paymentCmd = new SqlCommand(insertPaymentQuery, connection))
        {
            paymentCmd.Parameters.AddWithValue("@BillId", billId);
            paymentCmd.Parameters.AddWithValue("@PaymentDate", paymentDate);
            paymentCmd.Parameters.AddWithValue("@Amount", amount);
            paymentId = Convert.ToInt32(await paymentCmd.ExecuteScalarAsync());
        }

        return new Payment
        {
            PaymentId = paymentId,
            BillId = billId,
            PaymentDate = paymentDate,
            Amount = amount
        };
    }

    public async Task<Payment?> GetPaymentByBillIdAsync(int billId)
    {
        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string query = @"
            SELECT TOP 1 payment_id, bill_id, payment_date, amount
            FROM Payments
            WHERE bill_id = @BillId
            ORDER BY payment_id DESC;";

        await using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@BillId", billId);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return new Payment
        {
            PaymentId = reader.GetInt32(0),
            BillId = reader.GetInt32(1),
            PaymentDate = reader.GetDateTime(2),
            Amount = reader.GetDecimal(3)
        };
    }
}
