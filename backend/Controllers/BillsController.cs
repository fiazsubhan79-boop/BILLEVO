using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;

// Inheritance: ControllerBase
[ApiController]
[Route("api/bills")]
public class BillsController : ControllerBase
{
    private readonly BillManager _billManager;

    // Dependency Injection (Composition)
    public BillsController(BillManager billManager)
    {
        _billManager = billManager;
    }

    // Function: get all bills for a user
    [HttpGet("user/{userId}")]
    public async Task<IActionResult> GetBillsByUser(int userId)
    {
        if (userId <= 0)
            return BadRequest(new { ok = false, error = "Invalid userId." });

        List<Bill> bills = await _billManager.GetBillsByUserAsync(userId);
        return Ok(new { ok = true, bills });
    }

    // Function: get unpaid bills for a user
    [HttpGet("user/{userId}/unpaid")]
    public async Task<IActionResult> GetUnpaidBillsByUser(int userId)
    {
        if (userId <= 0)
            return BadRequest(new { ok = false, error = "Invalid userId." });

        List<Bill> bills = await _billManager.GetUnpaidBillsByUserAsync(userId);
        return Ok(new { ok = true, bills });
    }

    // Function: create a new bill
    [HttpPost]
    public async Task<IActionResult> CreateBill([FromBody] Bill bill)
    {
        if (bill == null || bill.UserId <= 0 || bill.Amount <= 0)
            return BadRequest(new { ok = false, error = "Valid userId and amount are required." });

        if (string.IsNullOrWhiteSpace(bill.Status))
            bill.Status = "Unpaid";

        int billId = await _billManager.CreateBillAsync(bill);
        return Ok(new { ok = true, billId, bill });
    }

    // Function: mark a bill as paid
    [HttpPost("{billId}/pay")]
    public async Task<IActionResult> MarkBillAsPaid(int billId)
    {
        if (billId <= 0)
            return BadRequest(new { ok = false, error = "Invalid billId." });

        Payment? payment = await _billManager.MarkBillAsPaidAsync(billId);
        if (payment == null)
            return NotFound(new { ok = false, error = "Bill not found." });

        return Ok(new { ok = true, message = "Bill marked as paid.", payment });
    }
}
