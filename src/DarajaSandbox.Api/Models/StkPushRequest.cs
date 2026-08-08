namespace DarajaSandbox.Api.Models;

public class StkPushRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string CheckoutRequestId { get; set; } = Guid.NewGuid().ToString("N");
    public string StoreId { get; set; } = default!;
    public string PhoneNumber { get; set; } = default!;
    public decimal Amount { get; set; }
    public string BusinessShortCode { get; set; } = default!;
    public StkPushStatus Status { get; set; } = StkPushStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public string? ResultDesc { get; set; }
}

public enum StkPushStatus
{
    Pending,
    Success,
    Failed,
    Timeout
}