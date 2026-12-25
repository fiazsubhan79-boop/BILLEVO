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
            VALUES (@UserId, @SubscriptionId, @Amount, @DueDate, @Status);
            SELECT CAST(SCOPE_IDENTITY() AS INT);";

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
        return allBills.FindAll(b => !b.Status.Equals("Paid", StringComparison.OrdinalIgnoreCase));
    }

    public async Task<Payment?> MarkBillAsPaidAsync(int billId)
    {
        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string selectQuery = "SELECT user_id, subscription_id, amount, due_date, status FROM Bills WHERE bill_id = @BillId;";
        int userId;
        int? subscriptionId;
        decimal amount;
        DateTime dueDate;
        string status;

        await using (var selectCmd = new SqlCommand(selectQuery, connection))
        {
            selectCmd.Parameters.AddWithValue("@BillId", billId);
            await using var reader = await selectCmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                return null;
            }

            userId = reader.GetInt32(0);
            subscriptionId = reader.IsDBNull(1) ? null : reader.GetInt32(1);
            amount = reader.GetDecimal(2);
            dueDate = reader.GetDateTime(3);
            status = reader.GetString(4);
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

        // Mark any pending reminders for this paid bill as sent so no emails go out for it
        const string clearRemindersQuery = "UPDATE Reminders SET is_sent = 1 WHERE bill_id = @BillId AND is_sent = 0;";
        await using (var clearCmd = new SqlCommand(clearRemindersQuery, connection))
        {
            clearCmd.Parameters.AddWithValue("@BillId", billId);
            await clearCmd.ExecuteNonQueryAsync();
        }

        DateTime paymentDate = DateTime.Now;
        const string insertPaymentQuery = @"
            INSERT INTO Payments (bill_id, payment_date, amount)
            VALUES (@BillId, @PaymentDate, @Amount);
            SELECT CAST(SCOPE_IDENTITY() AS INT);";

        int paymentId;
        await using (var paymentCmd = new SqlCommand(insertPaymentQuery, connection))
        {
            paymentCmd.Parameters.AddWithValue("@BillId", billId);
            paymentCmd.Parameters.AddWithValue("@PaymentDate", paymentDate);
            paymentCmd.Parameters.AddWithValue("@Amount", amount);
            paymentId = Convert.ToInt32(await paymentCmd.ExecuteScalarAsync());
        }

        // Automatically generate the next recurring bill if this bill is linked to a subscription
        if (subscriptionId.HasValue)
        {
            await GenerateNextRecurringBillAsync(connection, userId, subscriptionId.Value, amount, dueDate);
        }

        return new Payment
        {
            PaymentId = paymentId,
            BillId = billId,
            PaymentDate = paymentDate,
            Amount = amount
        };
    }

    private async Task GenerateNextRecurringBillAsync(
        SqlConnection connection,
        int userId,
        int subscriptionId,
        decimal fallbackAmount,
        DateTime currentDueDate)
    {
        const string subQuery = "SELECT amount, billing_cycle FROM Subscriptions WHERE subscription_id = @SubId;";
        decimal subAmount = fallbackAmount;
        string cycle = string.Empty;

        await using (var subCmd = new SqlCommand(subQuery, connection))
        {
            subCmd.Parameters.AddWithValue("@SubId", subscriptionId);
            await using var reader = await subCmd.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                return;
            }
            subAmount = reader.GetDecimal(0);
            cycle = reader.GetString(1);
        }

        DateTime nextDueDate = cycle.Trim().ToLowerInvariant() switch
        {
            "monthly" => currentDueDate.Date.AddMonths(1),
            "yearly" => currentDueDate.Date.AddYears(1),
            "weekly" => currentDueDate.Date.AddDays(7),
            _ => DateTime.MinValue
        };

        if (nextDueDate == DateTime.MinValue)
        {
            return;
        }

        // Avoid duplicate next bills if one already exists for the same subscription and due date
        const string existsQuery = @"
            SELECT COUNT(1)
            FROM Bills
            WHERE subscription_id = @SubId
              AND due_date = @NextDueDate;";
        await using (var existsCmd = new SqlCommand(existsQuery, connection))
        {
            existsCmd.Parameters.AddWithValue("@SubId", subscriptionId);
            existsCmd.Parameters.AddWithValue("@NextDueDate", nextDueDate);
            if (Convert.ToInt32(await existsCmd.ExecuteScalarAsync()) > 0)
            {
                return;
            }
        }

        // Advance subscription due_date so trg_SetSubscriptionStatus updates its status
        const string updateSubQuery = "UPDATE Subscriptions SET due_date = @NextDueDate WHERE subscription_id = @SubId;";
        await using (var updateSubCmd = new SqlCommand(updateSubQuery, connection))
        {
            updateSubCmd.Parameters.AddWithValue("@NextDueDate", nextDueDate);
            updateSubCmd.Parameters.AddWithValue("@SubId", subscriptionId);
            await updateSubCmd.ExecuteNonQueryAsync();
        }

        await CreateBillAsync(new Bill
        {
            UserId = userId,
            SubscriptionId = subscriptionId,
            Amount = subAmount,
            DueDate = nextDueDate,
            Status = "Unpaid"
        });
    }

    public async Task<bool> UpdateUnpaidBillForSubscriptionAsync(int subscriptionId, decimal amount, DateTime newDueDate)
    {
        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string findQuery = @"
            SELECT TOP 1 bill_id
            FROM Bills
            WHERE subscription_id = @SubId
              AND status <> 'Paid'
            ORDER BY due_date ASC;";

        object? result;
        await using (var findCmd = new SqlCommand(findQuery, connection))
        {
            findCmd.Parameters.AddWithValue("@SubId", subscriptionId);
            result = await findCmd.ExecuteScalarAsync();
        }

        if (result == null || result == DBNull.Value)
        {
            return false;
        }

        int billId = Convert.ToInt32(result);

        const string updateQuery = @"
            UPDATE Bills
            SET amount = @Amount,
                due_date = @DueDate
            WHERE bill_id = @BillId;";

        await using (var updateCmd = new SqlCommand(updateQuery, connection))
        {
            updateCmd.Parameters.AddWithValue("@Amount", amount);
            updateCmd.Parameters.AddWithValue("@DueDate", newDueDate.Date);
            updateCmd.Parameters.AddWithValue("@BillId", billId);
            await updateCmd.ExecuteNonQueryAsync();
        }

        await ReminderService.UpdateRemindersForBillAsync(billId, newDueDate);
        return true;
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
