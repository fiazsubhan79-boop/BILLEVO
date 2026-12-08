using System;

/// <summary>
/// Represents a recorded payment associated with a bill.
/// </summary>
public class Payment
{
    public int PaymentId { get; set; }
    public int BillId { get; set; }
    public DateTime PaymentDate { get; set; }
    public decimal Amount { get; set; }

    public Payment()
    {
    }

    public Payment(int paymentId, int billId, DateTime paymentDate, decimal amount)
    {
        PaymentId = paymentId;
        BillId = billId;
        PaymentDate = paymentDate;
        Amount = amount;
    }
}
