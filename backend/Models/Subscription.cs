using System;

/// <summary>
/// Represents an individual recurring subscription for a user.
/// </summary>
public class Subscription
{
    public int SubscriptionId { get; set; }
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string BillingCycle { get; set; } = string.Empty;
    public DateTime DueDate { get; set; }
    public string Status { get; set; } = "Active";

    public Subscription()
    {
    }

    public Subscription(int subscriptionId, int userId, string name, decimal amount, string billingCycle, DateTime dueDate, string status = "Active")
    {
        SubscriptionId = subscriptionId;
        UserId = userId;
        Name = name;
        Amount = amount;
        BillingCycle = billingCycle;
        DueDate = dueDate;
        Status = status;
    }
}
