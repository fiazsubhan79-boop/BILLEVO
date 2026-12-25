using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

/// <summary>
/// Performs CRUD operations for user subscriptions.
/// </summary>
public class SubscriptionManager
{
    public DatabaseConnection DbConnection { get; set; }

    public SubscriptionManager()
    {
        DbConnection = new DatabaseConnection();
    }

    public SubscriptionManager(DatabaseConnection dbConnection)
    {
        DbConnection = dbConnection;
    }

    public async Task<int> AddSubscriptionAsync(Subscription subscription)
    {
        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string query = @"
            INSERT INTO Subscriptions (user_id, name, amount, billing_cycle, due_date, status)
            VALUES (@UserId, @Name, @Amount, @BillingCycle, @DueDate, @Status);
            SELECT CAST(SCOPE_IDENTITY() AS INT);";

        await using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@UserId", subscription.UserId);
        cmd.Parameters.AddWithValue("@Name", subscription.Name);
        cmd.Parameters.AddWithValue("@Amount", subscription.Amount);
        cmd.Parameters.AddWithValue("@BillingCycle", subscription.BillingCycle);
        cmd.Parameters.AddWithValue("@DueDate", subscription.DueDate.Date);
        cmd.Parameters.AddWithValue("@Status", subscription.Status);

        int subscriptionId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
        subscription.SubscriptionId = subscriptionId;
        return subscriptionId;
    }

    public async Task<List<Subscription>> GetSubscriptionsByUserAsync(int userId)
    {
        var subscriptions = new List<Subscription>();

        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string query = @"
            SELECT subscription_id, user_id, name, amount, billing_cycle, due_date, status
            FROM Subscriptions
            WHERE user_id = @UserId
            ORDER BY due_date ASC;";

        await using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@UserId", userId);

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            subscriptions.Add(new Subscription
            {
                SubscriptionId = reader.GetInt32(0),
                UserId = reader.GetInt32(1),
                Name = reader.GetString(2),
                Amount = reader.GetDecimal(3),
                BillingCycle = reader.GetString(4),
                DueDate = reader.GetDateTime(5),
                Status = reader.GetString(6)
            });
        }

        return subscriptions;
    }

    public async Task<Subscription?> GetSubscriptionByIdAsync(int subscriptionId)
    {
        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string query = @"
            SELECT subscription_id, user_id, name, amount, billing_cycle, due_date, status
            FROM Subscriptions
            WHERE subscription_id = @SubscriptionId;";

        await using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@SubscriptionId", subscriptionId);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return new Subscription
        {
            SubscriptionId = reader.GetInt32(0),
            UserId = reader.GetInt32(1),
            Name = reader.GetString(2),
            Amount = reader.GetDecimal(3),
            BillingCycle = reader.GetString(4),
            DueDate = reader.GetDateTime(5),
            Status = reader.GetString(6)
        };
    }

    public async Task<bool> UpdateSubscriptionAsync(Subscription subscription)
    {
        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string query = @"
            UPDATE Subscriptions
            SET name = @Name,
                amount = @Amount,
                billing_cycle = @BillingCycle,
                due_date = @DueDate,
                status = @Status
            WHERE subscription_id = @SubscriptionId AND user_id = @UserId;";

        await using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@SubscriptionId", subscription.SubscriptionId);
        cmd.Parameters.AddWithValue("@UserId", subscription.UserId);
        cmd.Parameters.AddWithValue("@Name", subscription.Name);
        cmd.Parameters.AddWithValue("@Amount", subscription.Amount);
        cmd.Parameters.AddWithValue("@BillingCycle", subscription.BillingCycle);
        cmd.Parameters.AddWithValue("@DueDate", subscription.DueDate.Date);
        cmd.Parameters.AddWithValue("@Status", subscription.Status);

        int rowsAffected = await cmd.ExecuteNonQueryAsync();
        return rowsAffected > 0;
    }

    public async Task<bool> DeleteSubscriptionAsync(int subscriptionId, int userId)
    {
        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string query = @"
            DELETE FROM Subscriptions
            WHERE subscription_id = @SubscriptionId AND user_id = @UserId;";

        await using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@SubscriptionId", subscriptionId);
        cmd.Parameters.AddWithValue("@UserId", userId);

        int rowsAffected = await cmd.ExecuteNonQueryAsync();
        return rowsAffected > 0;
    }
}
