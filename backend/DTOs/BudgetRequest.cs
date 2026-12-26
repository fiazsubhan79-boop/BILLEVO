using System.ComponentModel.DataAnnotations;

// Encapsulation: Budget DTO
public class BudgetRequest
{
    [Required(ErrorMessage = "User ID is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "User ID must be greater than 0.")]
    public int UserId { get; set; }

    [Required(ErrorMessage = "Monthly spending limit is required.")]
    [Range(0.01, double.MaxValue, ErrorMessage = "Monthly spending limit must be greater than 0.")]
    public decimal MonthlySpendingLimit { get; set; }

    // Polymorphism: constructor overloading
    public BudgetRequest()
    {
    }

    public BudgetRequest(int userId, decimal monthlySpendingLimit)
    {
        UserId = userId;
        MonthlySpendingLimit = monthlySpendingLimit;
    }
}
