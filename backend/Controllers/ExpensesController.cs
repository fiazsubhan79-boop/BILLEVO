using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

// [ApiController] = enables automatic JSON parsing & validation; [Route] = base URL is /api/expenses
// ControllerBase = built-in ASP.NET class that gives us Ok(), BadRequest(), NotFound(), etc.
[ApiController]
[Route("api/expenses")]
public class ExpensesController : ControllerBase
{
    private readonly ExpenseManager _expenseManager;

    // Default constructor: [ActivatorUtilitiesConstructor] tells ASP.NET to use this constructor when ExpenseManager is not in DI
    [ActivatorUtilitiesConstructor]
    public ExpensesController()
    {
        _expenseManager = new ExpenseManager();
    }

    // Parameterized constructor: receives ExpenseManager if registered in Dependency Injection
    public ExpensesController(ExpenseManager expenseManager)
    {
        _expenseManager = expenseManager;
    }

    // [HttpGet] = handles GET /api/expenses/budget/5
    // Fetches the saved monthly budget limit for a specific user
    [HttpGet("budget/{userId}")]
    public async Task<IActionResult> GetBudget(int userId)
    {
        if (userId <= 0)
            return BadRequest(new { ok = false, error = "Invalid userId." });

        Budget? budget = await _expenseManager.GetBudgetAsync(userId);
        if (budget == null)
            return NotFound(new { ok = false, error = "No budget found for this user." });

        return Ok(new { ok = true, budget });
    }

    // [HttpPost] = handles POST /api/expenses/budget
    // [FromBody] = reads userId and monthlySpendingLimit from JSON into our BudgetRequest DTO
    [HttpPost("budget")]
    public async Task<IActionResult> SetBudget([FromBody] BudgetRequest request)
    {
        if (request == null || request.UserId <= 0 || request.MonthlySpendingLimit <= 0)
            return BadRequest(new { ok = false, error = "Valid userId and monthlySpendingLimit are required." });

        // Saves a new budget row or updates the existing budget for this user
        await _expenseManager.SetMonthlyBudgetAsync(request.UserId, request.MonthlySpendingLimit);

        return Ok(new
        {
            ok = true,
            message = "Monthly budget saved successfully.",
            userId = request.UserId,
            monthlySpendingLimit = request.MonthlySpendingLimit
        });
    }

    // [HttpGet] = handles GET /api/expenses/monthly/5?year=2026&month=12
    // [FromQuery] = reads optional ?year=...&month=... values from the URL
    [HttpGet("monthly/{userId}")]
    public async Task<IActionResult> GetMonthlyExpenses(int userId, [FromQuery] int? year, [FromQuery] int? month)
    {
        if (userId <= 0)
            return BadRequest(new { ok = false, error = "Invalid userId." });

        // ?? (null-coalescing): if year/month is not given in URL, use current year/month
        int targetYear = year ?? DateTime.Now.Year;
        int targetMonth = month ?? DateTime.Now.Month;

        if (targetMonth < 1 || targetMonth > 12)
            return BadRequest(new { ok = false, error = "Month must be between 1 and 12." });

        // Calculate total bills for the month, budget limit, remaining amount, and over-budget status
        decimal totalExpenses = await _expenseManager.CalculateMonthlyExpensesAsync(userId, targetYear, targetMonth);
        Budget? budget = await _expenseManager.GetBudgetAsync(userId);
        decimal remainingBudget = await _expenseManager.GetRemainingBudgetAsync(userId, targetYear, targetMonth);
        bool isOverBudget = await _expenseManager.IsOverBudgetAsync(userId, targetYear, targetMonth);

        return Ok(new
        {
            ok = true,
            userId,
            year = targetYear,
            month = targetMonth,
            monthlyLimit = budget?.MonthlySpendingLimit ?? 0m,
            totalExpenses,
            remainingBudget,
            isOverBudget
        });
    }
}
