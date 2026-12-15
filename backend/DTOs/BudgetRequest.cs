using System.ComponentModel.DataAnnotations;

// DTO (Data Transfer Object): carries budget data from the frontend to the backend API
public class BudgetRequest
{
    // [Required] = field must be provided; [Range] = userId must be 1 or greater
    [Required(ErrorMessage = "User ID is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "User ID must be greater than 0.")]
    public int UserId { get; set; }

    // Monthly spending limit must be a positive number (greater than 0)
    [Required(ErrorMessage = "Monthly spending limit is required.")]
    [Range(0.01, double.MaxValue, ErrorMessage = "Monthly spending limit must be greater than 0.")]
    public decimal MonthlySpendingLimit { get; set; }

    // Empty constructor: ASP.NET uses this automatically when reading JSON from a request
    public BudgetRequest()
    {
    }

    // Parameterized constructor: lets us create BudgetRequest(userId, limit) directly in code
    public BudgetRequest(int userId, decimal monthlySpendingLimit)
    {
        UserId = userId;
        MonthlySpendingLimit = monthlySpendingLimit;
    }
}
