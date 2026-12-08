using System;

/// <summary>
/// Represents a bill with amount, due date, and payment status.
/// </summary>
public class Bill
{
    public int BillId { get; set; }
    public int UserId { get; set; }
    public int? SubscriptionId { get; set; }
    public decimal Amount { get; set; }
    public DateTime DueDate { get; set; }
    public string Status { get; set; } = "Unpaid";

    public Bill()
    {
    }

    public Bill(int billId, int userId, int? subscriptionId, decimal amount, DateTime dueDate, string status = "Unpaid")
    {
        BillId = billId;
        UserId = userId;
        SubscriptionId = subscriptionId;
        Amount = amount;
        DueDate = dueDate;
        Status = status;
    }
}
