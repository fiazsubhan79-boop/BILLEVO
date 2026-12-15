using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;

// [ApiController] = enables automatic JSON & validation; [Route] = base URL is /api/bills
// ControllerBase = built-in ASP.NET class that gives us Ok(), BadRequest(), NotFound(), etc.
[ApiController]
[Route("api/bills")]
public class BillsController : ControllerBase
{
    private readonly BillManager _billManager;

    // Default constructor: creates its own BillManager object
    public BillsController()
    {
        _billManager = new BillManager();
    }

    // Parameterized constructor: receives BillManager from ASP.NET Dependency Injection
    public BillsController(BillManager billManager)
    {
        _billManager = billManager;
    }

    // [HttpGet] = handles GET /api/bills/user/5
    // async/await = waits for database without freezing the server
    [HttpGet("user/{userId}")]
    public async Task<IActionResult> GetBillsByUser(int userId)
    {
        if (userId <= 0)
            return BadRequest(new { ok = false, error = "Invalid userId." });

        List<Bill> bills = await _billManager.GetBillsByUserAsync(userId);
        return Ok(new { ok = true, bills });
    }

    // [HttpGet] = handles GET /api/bills/user/5/unpaid
    [HttpGet("user/{userId}/unpaid")]
    public async Task<IActionResult> GetUnpaidBillsByUser(int userId)
    {
        if (userId <= 0)
            return BadRequest(new { ok = false, error = "Invalid userId." });

        List<Bill> bills = await _billManager.GetUnpaidBillsByUserAsync(userId);
        return Ok(new { ok = true, bills });
    }

    // [HttpPost] = handles POST /api/bills
    // [FromBody] = reads the Bill object from the request's JSON body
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

    // [HttpPost] = handles POST /api/bills/10/pay to mark a bill as Paid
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
