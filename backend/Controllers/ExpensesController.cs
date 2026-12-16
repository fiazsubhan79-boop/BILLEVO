using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;

// Handles expense and budget APIs (/api/expenses)
[ApiController]
[Route("api/expenses")]
public class ExpensesController : ControllerBase
{
    private readonly ExpenseManager _expenseManager;

    // Default constructor: creates its own ExpenseManager
    public ExpensesController()
    {
        _expenseManager = new ExpenseManager();
    }

    // Parameterized constructor: receives ExpenseManager from ASP.NET
    public ExpensesController(ExpenseManager expenseManager)
    {
        _expenseManager = expenseManager;
    }

    // GET /api/expenses/summary/5 -> returns current month's expenses and budget
    [HttpGet("summary/{userId}")]
    public async Task<IActionResult> GetMonthlySummary(int userId)
    {
        if (userId <= 0)
            return BadRequest(new { ok = false, error = "Invalid userId." });

        int year = DateTime.Now.Year;
        int month = DateTime.Now.Month;

        Budget? budget = await _expenseManager.GetBudgetAsync(userId);
        decimal totalExpenses = await _expenseManager.CalculateMonthlyExpensesAsync(userId, year, month);
        decimal remaining = await _expenseManager.GetRemainingBudgetAsync(userId, year, month);
        bool isOverBudget = await _expenseManager.IsOverBudgetAsync(userId, year, month);

        decimal limit = 0;
        if (budget != null)
            limit = budget.MonthlySpendingLimit;

        return Ok(new
        {
            ok = true,
            year,
            month,
            monthlyLimit = limit,
            totalExpenses,
            remaining,
            isOverBudget
        });
    }

    // POST /api/expenses/budget -> sets or updates the user's monthly budget
    [HttpPost("budget")]
    public async Task<IActionResult> SetMonthlyBudget([FromBody] Budget budget)
    {
        if (budget == null || budget.UserId <= 0 || budget.MonthlySpendingLimit < 0)
            return BadRequest(new { ok = false, error = "Valid userId and limit are required." });

        await _expenseManager.SetMonthlyBudgetAsync(budget.UserId, budget.MonthlySpendingLimit);
        return Ok(new { ok = true, message = "Monthly budget updated." });
    }
}
