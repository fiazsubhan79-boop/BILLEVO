using System;
using System.ComponentModel.DataAnnotations;

/// <summary>
/// Request payload for creating or updating a recurring subscription.
/// </summary>
public class SubscriptionRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "A valid user ID is required.")]
    public int UserId { get; set; }

    [Required(ErrorMessage = "Subscription name is required.")]
    [StringLength(100, MinimumLength = 1, ErrorMessage = "Subscription name must be between 1 and 100 characters.")]
    public string Name { get; set; } = string.Empty;

    [Range(0.01, 10000000, ErrorMessage = "Amount must be greater than zero.")]
    public decimal Amount { get; set; }

    [Required(ErrorMessage = "Billing cycle is required.")]
    [StringLength(30, ErrorMessage = "Billing cycle cannot exceed 30 characters.")]
    public string BillingCycle { get; set; } = "Monthly";

    [Required(ErrorMessage = "Due date is required.")]
    public DateTime DueDate { get; set; }

    [StringLength(30, ErrorMessage = "Status cannot exceed 30 characters.")]
    public string Status { get; set; } = "Active";
}
