namespace DarajaSandbox.Api.Models;

public record InitiateRequest(string StoreId, string PhoneNumber, decimal Amount, string BusinessShortCode);

public record InitiateResponse(string CheckoutRequestId, string Message);

public record CallbackBody(string CheckoutRequestId, int ResultCode, string ResultDesc, string StoreId);

public record StatusResponse(string CheckoutRequestId, string Status, string? ResultDesc);
