/// <summary>
/// Represents a user's monthly spending budget limit.
/// </summary>
public class Budget
{
    public int BudgetId { get; set; }
    public int UserId { get; set; }
    public decimal MonthlySpendingLimit { get; set; }

    public Budget()
    {
    }

    public Budget(int budgetId, int userId, decimal monthlySpendingLimit)
    {
        BudgetId = budgetId;
        UserId = userId;
        MonthlySpendingLimit = monthlySpendingLimit;
    }
}
