using System;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

/// <summary>
/// Calculates monthly expenses and compares spending against the user's monthly budget.
/// </summary>
public class ExpenseManager
{
    public DatabaseConnection DbConnection { get; set; }

    public ExpenseManager()
    {
        DbConnection = new DatabaseConnection();
    }

    public ExpenseManager(DatabaseConnection dbConnection)
    {
        DbConnection = dbConnection;
    }

    public async Task SetMonthlyBudgetAsync(int userId, decimal monthlySpendingLimit)
    {
        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string query = @"
            IF EXISTS (SELECT 1 FROM Budget WHERE user_id = @UserId)
                UPDATE Budget SET monthly_spending_limit = @Limit WHERE user_id = @UserId;
            ELSE
                INSERT INTO Budget (user_id, monthly_spending_limit) VALUES (@UserId, @Limit);";

        await using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@UserId", userId);
        cmd.Parameters.AddWithValue("@Limit", monthlySpendingLimit);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<Budget?> GetBudgetAsync(int userId)
    {
        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string query = @"
            SELECT budget_id, user_id, monthly_spending_limit
            FROM Budget
            WHERE user_id = @UserId;";

        await using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@UserId", userId);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return new Budget
        {
            BudgetId = reader.GetInt32(0),
            UserId = reader.GetInt32(1),
            MonthlySpendingLimit = reader.GetDecimal(2)
        };
    }

    public async Task<decimal> CalculateMonthlyExpensesAsync(int userId, int year, int month)
    {
        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string query = @"
            SELECT ISNULL(SUM(amount), 0)
            FROM Bills
            WHERE user_id = @UserId
              AND YEAR(due_date) = @Year
              AND MONTH(due_date) = @Month;";

        await using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@UserId", userId);
        cmd.Parameters.AddWithValue("@Year", year);
        cmd.Parameters.AddWithValue("@Month", month);

        return Convert.ToDecimal(await cmd.ExecuteScalarAsync());
    }

    public async Task<decimal> GetRemainingBudgetAsync(int userId, int year, int month)
    {
        Budget? budget = await GetBudgetAsync(userId);
        decimal limit = budget?.MonthlySpendingLimit ?? 0m;
        decimal expenses = await CalculateMonthlyExpensesAsync(userId, year, month);
        return limit - expenses;
    }

    public async Task<bool> IsOverBudgetAsync(int userId, int year, int month)
    {
        Budget? budget = await GetBudgetAsync(userId);
        if (budget == null)
        {
            return false;
        }

        decimal expenses = await CalculateMonthlyExpensesAsync(userId, year, month);
        return expenses > budget.MonthlySpendingLimit;
    }
}
