using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

/// <summary>
/// Generates and saves monthly and yearly expense reports.
/// </summary>
public class ReportManager
{
    public DatabaseConnection DbConnection { get; set; }
    public ExpenseManager ExpenseService { get; set; }

    public ReportManager()
    {
        DbConnection = new DatabaseConnection();
        ExpenseService = new ExpenseManager(DbConnection);
    }

    public ReportManager(DatabaseConnection dbConnection, ExpenseManager expenseService)
    {
        DbConnection = dbConnection;
        ExpenseService = expenseService;
    }

    public async Task<string> GenerateMonthlyReportAsync(int userId, int year, int month)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"=== BILLEVO Monthly Expense Report ({year}-{month:D2}) ===");

        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string query = @"
            SELECT bill_id, amount, due_date, status
            FROM Bills
            WHERE user_id = @UserId
              AND YEAR(due_date) = @Year
              AND MONTH(due_date) = @Month
            ORDER BY due_date ASC;";

        decimal totalAmount = 0m;
        decimal paidAmount = 0m;
        decimal unpaidAmount = 0m;

        await using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@UserId", userId);
        cmd.Parameters.AddWithValue("@Year", year);
        cmd.Parameters.AddWithValue("@Month", month);

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            int billId = reader.GetInt32(0);
            decimal amount = reader.GetDecimal(1);
            DateTime dueDate = reader.GetDateTime(2);
            string status = reader.GetString(3);

            totalAmount += amount;
            if (status.Equals("Paid", StringComparison.OrdinalIgnoreCase))
            {
                paidAmount += amount;
            }
            else
            {
                unpaidAmount += amount;
            }

            sb.AppendLine($"Bill #{billId} | Due: {dueDate:yyyy-MM-dd} | Amount: {amount:F2} | Status: {status}");
        }

        Budget? budget = await ExpenseService.GetBudgetAsync(userId);
        decimal limit = budget?.MonthlySpendingLimit ?? 0m;
        decimal remaining = limit - totalAmount;

        sb.AppendLine("---------------------------------------------");
        sb.AppendLine($"Total Expenses : {totalAmount:F2}");
        sb.AppendLine($"Paid Amount    : {paidAmount:F2}");
        sb.AppendLine($"Unpaid Amount  : {unpaidAmount:F2}");
        sb.AppendLine($"Monthly Budget : {limit:F2}");
        sb.AppendLine($"Remaining      : {remaining:F2}");

        return sb.ToString();
    }

    public async Task<string> GenerateYearlyReportAsync(int userId, int year)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"=== BILLEVO Yearly Expense Report ({year}) ===");

        await using var connection = DbConnection.CreateConnection();
        await connection.OpenAsync();

        const string query = @"
            SELECT MONTH(due_date) AS BillMonth, ISNULL(SUM(amount), 0) AS MonthlyTotal
            FROM Bills
            WHERE user_id = @UserId
              AND YEAR(due_date) = @Year
            GROUP BY MONTH(due_date)
            ORDER BY MONTH(due_date) ASC;";

        decimal yearlyTotal = 0m;

        await using var cmd = new SqlCommand(query, connection);
        cmd.Parameters.AddWithValue("@UserId", userId);
        cmd.Parameters.AddWithValue("@Year", year);

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            int month = reader.GetInt32(0);
            decimal monthlyTotal = reader.GetDecimal(1);
            yearlyTotal += monthlyTotal;

            sb.AppendLine($"Month {month:D2} : {monthlyTotal:F2}");
        }

        sb.AppendLine("---------------------------------------------");
        sb.AppendLine($"Yearly Total : {yearlyTotal:F2}");

        return sb.ToString();
    }

    public void SaveReportToFile(string reportContent, string filePath)
    {
        string? directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(filePath, reportContent);
    }
}
