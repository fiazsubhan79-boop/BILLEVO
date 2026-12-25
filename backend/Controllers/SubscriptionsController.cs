using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/subscriptions")]
public class SubscriptionsController : ControllerBase
{
    private readonly SubscriptionManager _subscriptionManager;
    private readonly BillManager _billManager;

    public SubscriptionsController()
    {
        _subscriptionManager = new SubscriptionManager();
        _billManager = new BillManager();
    }

    [HttpGet("user/{userId}")]
    public async Task<IActionResult> GetSubscriptionsByUser(int userId)
    {
        if (userId <= 0)
            return BadRequest(new { ok = false, error = "Invalid userId." });

        List<Subscription> subscriptions = await _subscriptionManager.GetSubscriptionsByUserAsync(userId);
        return Ok(new { ok = true, subscriptions });
    }

    [HttpPost]
    public async Task<IActionResult> CreateSubscription([FromBody] Subscription subscription)
    {
        if (subscription == null || subscription.UserId <= 0 || string.IsNullOrWhiteSpace(subscription.Name) || subscription.Amount <= 0)
            return BadRequest(new { ok = false, error = "Valid userId, name, and amount are required." });

        if (string.IsNullOrWhiteSpace(subscription.BillingCycle))
            subscription.BillingCycle = "Monthly";

        if (string.IsNullOrWhiteSpace(subscription.Status))
            subscription.Status = "Active";

        try
        {
            int subscriptionId = await _subscriptionManager.AddSubscriptionAsync(subscription);
            int billId = await _billManager.CreateBillForSubscriptionAsync(subscription);

            return Ok(new { ok = true, subscriptionId, billId, subscription });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[SUBSCRIPTIONS][CREATE ERROR] {ex.Message}");
            return StatusCode(500, new { ok = false, error = ex.Message });
        }
    }

    [HttpPut("{subscriptionId}")]
    public async Task<IActionResult> UpdateSubscription(int subscriptionId, [FromBody] Subscription subscription)
    {
        if (subscriptionId <= 0 || subscription == null || subscription.UserId <= 0 || string.IsNullOrWhiteSpace(subscription.Name) || subscription.Amount <= 0)
            return BadRequest(new { ok = false, error = "Valid subscriptionId, userId, name, and amount are required." });

        subscription.SubscriptionId = subscriptionId;
        bool updated = await _subscriptionManager.UpdateSubscriptionAsync(subscription);
        if (!updated)
            return NotFound(new { ok = false, error = "Subscription not found." });

        await _billManager.UpdateUnpaidBillForSubscriptionAsync(
            subscriptionId,
            subscription.Amount,
            subscription.DueDate);

        return Ok(new { ok = true, subscription });
    }

    [HttpDelete("{subscriptionId}")]
    public async Task<IActionResult> DeleteSubscription(int subscriptionId, [FromQuery] int userId = 1)
    {
        if (subscriptionId <= 0 || userId <= 0)
            return BadRequest(new { ok = false, error = "Invalid subscriptionId or userId." });

        bool deleted = await _subscriptionManager.DeleteSubscriptionAsync(subscriptionId, userId);
        if (!deleted)
            return NotFound(new { ok = false, error = "Subscription not found." });

        return Ok(new { ok = true, message = "Subscription deleted." });
    }
}
