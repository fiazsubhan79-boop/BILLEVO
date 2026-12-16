using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// Exposes REST endpoints for managing user subscriptions.
/// </summary>
[ApiController]
[Route("api/subscriptions")]
public class SubscriptionsController : ControllerBase
{
    private readonly SubscriptionManager _subscriptionManager;
    private readonly BillManager _billManager;

    public SubscriptionsController(SubscriptionManager subscriptionManager, BillManager billManager)
    {
        _subscriptionManager = subscriptionManager;
        _billManager = billManager;
    }

    [HttpGet]
    public async Task<IActionResult> GetByUser([FromQuery] int userId)
    {
        if (userId <= 0)
        {
            return BadRequest(new { ok = false, error = "A valid userId query parameter is required." });
        }

        try
        {
            var subscriptions = await _subscriptionManager.GetSubscriptionsByUserAsync(userId);
            return Ok(new { ok = true, subscriptions });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[SUBSCRIPTIONS][GET ERROR] {ex.Message}");
            return StatusCode(500, new { ok = false, error = "Failed to load subscriptions." });
        }
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        if (id <= 0)
        {
            return BadRequest(new { ok = false, error = "A valid subscription ID is required." });
        }

        try
        {
            var subscription = await _subscriptionManager.GetSubscriptionByIdAsync(id);
            if (subscription == null)
            {
                return NotFound(new { ok = false, error = "Subscription not found." });
            }

            return Ok(new { ok = true, subscription });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[SUBSCRIPTIONS][GET BY ID ERROR] {ex.Message}");
            return StatusCode(500, new { ok = false, error = "Failed to load subscription." });
        }
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SubscriptionRequest request)
    {
        var (isValid, errorMessage) = Validator.ValidateSubscriptionRequest(request);
        if (!isValid)
        {
            return BadRequest(new { ok = false, error = errorMessage });
        }

        try
        {
            var subscription = new Subscription
            {
                UserId = request.UserId,
                Name = request.Name.Trim(),
                Amount = request.Amount,
                BillingCycle = Validator.NormalizeBillingCycle(request.BillingCycle),
                DueDate = request.DueDate.Date,
                Status = Validator.NormalizeSubscriptionStatus(request.Status)
            };

            int subscriptionId = await _subscriptionManager.AddSubscriptionAsync(subscription);
            subscription.SubscriptionId = subscriptionId;

            // Generate the initial unpaid bill and schedule 2-day & due-date reminders
            await _billManager.CreateBillForSubscriptionAsync(subscription);

            return CreatedAtAction(
                nameof(GetById),
                new { id = subscriptionId },
                new
                {
                    ok = true,
                    message = "Subscription created successfully.",
                    subscription
                });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[SUBSCRIPTIONS][CREATE ERROR] {ex.Message}");
            return StatusCode(500, new { ok = false, error = "Failed to create subscription." });
        }
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] SubscriptionRequest request)
    {
        if (id <= 0)
        {
            return BadRequest(new { ok = false, error = "A valid subscription ID is required." });
        }

        var (isValid, errorMessage) = Validator.ValidateSubscriptionRequest(request);
        if (!isValid)
        {
            return BadRequest(new { ok = false, error = errorMessage });
        }

        try
        {
            var existing = await _subscriptionManager.GetSubscriptionByIdAsync(id);
            if (existing == null || existing.UserId != request.UserId)
            {
                return NotFound(new { ok = false, error = "Subscription not found." });
            }

            var updated = new Subscription
            {
                SubscriptionId = id,
                UserId = request.UserId,
                Name = request.Name.Trim(),
                Amount = request.Amount,
                BillingCycle = Validator.NormalizeBillingCycle(request.BillingCycle),
                DueDate = request.DueDate.Date,
                Status = Validator.NormalizeSubscriptionStatus(request.Status)
            };

            bool success = await _subscriptionManager.UpdateSubscriptionAsync(updated);
            if (!success)
            {
                return NotFound(new { ok = false, error = "Subscription not found." });
            }

            return Ok(new
            {
                ok = true,
                message = "Subscription updated successfully.",
                subscription = updated
            });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[SUBSCRIPTIONS][UPDATE ERROR] {ex.Message}");
            return StatusCode(500, new { ok = false, error = "Failed to update subscription." });
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, [FromQuery] int userId)
    {
        if (id <= 0 || userId <= 0)
        {
            return BadRequest(new { ok = false, error = "Valid subscription ID and userId are required." });
        }

        try
        {
            bool deleted = await _subscriptionManager.DeleteSubscriptionAsync(id, userId);
            if (!deleted)
            {
                return NotFound(new { ok = false, error = "Subscription not found." });
            }

            return Ok(new { ok = true, message = "Subscription deleted successfully." });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[SUBSCRIPTIONS][DELETE ERROR] {ex.Message}");
            return StatusCode(500, new { ok = false, error = "Failed to delete subscription." });
        }
    }
}
