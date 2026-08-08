using DarajaSandbox.Api.Data;
using DarajaSandbox.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DarajaSandbox.Api.Controllers;

[ApiController]
[Route("stkpush")]
public class StkPushController(SandboxDbContext db, IConfiguration config) : ControllerBase
{
    // POST /stkpush/initiate
    [HttpPost("initiate")]
    public async Task<IActionResult> Initiate([FromBody] InitiateRequest req)
    {
        // Security: require X-Api-Key header
        if (!Request.Headers.TryGetValue("X-Api-Key", out var key) ||
            key != config["Sandbox:SharedSecret"])
            return Unauthorized(new { error = "Missing or invalid X-Api-Key header." });

        var entity = new StkPushRequest
        {
            StoreId = req.StoreId,
            PhoneNumber = req.PhoneNumber,
            Amount = req.Amount,
            BusinessShortCode = req.BusinessShortCode
        };

        db.StkPushRequests.Add(entity);
        await db.SaveChangesAsync();

        return Ok(new InitiateResponse(entity.CheckoutRequestId, "STK Push initiated successfully."));
    }

    // POST /stkpush/callback/{storeId}
    [HttpPost("callback/{storeId}")]
    public async Task<IActionResult> Callback(string storeId, [FromBody] CallbackBody body)
    {
        var record = await db.StkPushRequests
            .Where(x => x.CheckoutRequestId == body.CheckoutRequestId
                     && x.Status != StkPushStatus.Success) // idempotency guard
            .FirstOrDefaultAsync();

        if (record is null)
        {
            // Already processed or unknown — return 200 to prevent M-Pesa retries
            return Ok(new { message = "Already processed or unknown transaction." });
        }

        if (record.StoreId != storeId)
            return BadRequest(new { error = "StoreId mismatch." });

        record.Status = body.ResultCode == 0 ? StkPushStatus.Success : StkPushStatus.Failed;
        record.ResultDesc = body.ResultDesc;
        record.CompletedAt = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Ok(new { message = "Callback processed." });
    }

    // GET /stkpush/status/{checkoutRequestId}
    [HttpGet("status/{checkoutRequestId}")]
    public async Task<IActionResult> Status(string checkoutRequestId)
    {
        var record = await db.StkPushRequests
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.CheckoutRequestId == checkoutRequestId);

        if (record is null) return NotFound(new { error = "Transaction not found." });

        return Ok(new StatusResponse(record.CheckoutRequestId, record.Status.ToString(), record.ResultDesc));
    }
}