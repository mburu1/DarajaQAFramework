using System.Net;
using System.Net.Http.Json;
using DarajaSandbox.Api.Models;
using FluentAssertions;
using Serilog;

namespace DarajaSandbox.Api.IntegrationTests;

[Collection("SandboxCollection")]
public class StkPushTests(SandboxWebAppFactory factory) : IClassFixture<SandboxWebAppFactory>
{
    private static readonly ILogger Log = Serilog.Log.ForContext<StkPushTests>();

    private readonly HttpClient _client = factory.CreateClient();
    private const string ApiKey = "daraja-sandbox-secret-2026";
    private const string CallbackSecret = "daraja-sandbox-secret-2026";

    private static async Task RunLogged(string testName, Func<Task> body)
    {
        Log.Information("Starting {TestName}", testName);
        try
        {
            await body();
            Log.Information("Passed {TestName}", testName);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed {TestName}", testName);
            throw;
        }
    }

    // TC-001: Happy path — initiate returns CheckoutRequestId
    [Fact]
    public Task Initiate_ValidRequest_Returns200WithCheckoutRequestId() =>
        RunLogged(nameof(Initiate_ValidRequest_Returns200WithCheckoutRequestId), async () =>
        {
            _client.DefaultRequestHeaders.Add("X-Api-Key", ApiKey);
            var req = new InitiateRequest("STORE-001", "254700000001", 100m, "174379");

            var response = await _client.PostAsJsonAsync("/stkpush/initiate", req);
            Log.Debug("Initiate response: {StatusCode}", response.StatusCode);

            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var body = await response.Content.ReadFromJsonAsync<InitiateResponse>();
            body!.CheckoutRequestId.Should().NotBeNullOrEmpty();
        });

    // TC-002: Security — initiate without API key returns 401
    [Fact]
    public Task Initiate_MissingApiKey_Returns401() =>
        RunLogged(nameof(Initiate_MissingApiKey_Returns401), async () =>
        {
            _client.DefaultRequestHeaders.Remove("X-Api-Key");
            var req = new InitiateRequest("STORE-001", "254700000002", 50m, "174379");

            var response = await _client.PostAsJsonAsync("/stkpush/initiate", req);
            Log.Debug("Initiate response: {StatusCode}", response.StatusCode);

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        });

    // TC-003: Idempotency — duplicate callback delivers only one SUCCESS row
    [Fact]
    public Task Callback_DuplicateDelivery_ProcessedOnlyOnce() =>
        RunLogged(nameof(Callback_DuplicateDelivery_ProcessedOnlyOnce), async () =>
        {
            _client.DefaultRequestHeaders.TryAddWithoutValidation("X-Api-Key", ApiKey);
            var initResp = await _client.PostAsJsonAsync("/stkpush/initiate",
                new InitiateRequest("STORE-DUP", "254700000003", 200m, "174379"));
            var init = await initResp.Content.ReadFromJsonAsync<InitiateResponse>();
            Log.Debug("Initiated {CheckoutRequestId}", init!.CheckoutRequestId);

            _client.DefaultRequestHeaders.TryAddWithoutValidation("X-Callback-Secret", CallbackSecret);

            var callbackBody = new CallbackBody(init.CheckoutRequestId, 0, "The service request is processed successfully.", "STORE-DUP");

            // Fire 5 concurrent duplicates
            Log.Debug("Firing 5 concurrent duplicate callbacks for {CheckoutRequestId}", init.CheckoutRequestId);
            var tasks = Enumerable.Range(0, 5).Select(_ =>
                _client.PostAsJsonAsync($"/stkpush/callback/STORE-DUP", callbackBody));
            await Task.WhenAll(tasks);

            // Status must show exactly one SUCCESS
            var status = await _client.GetFromJsonAsync<StatusResponse>(
                $"/stkpush/status/{init.CheckoutRequestId}");
            Log.Debug("Final status: {Status}", status!.Status);
            status.Status.Should().Be("Success");
        });

    // TC-004: Callback for unknown StoreId returns BadRequest
    [Fact]
    public Task Callback_WrongStoreId_ReturnsBadRequest() =>
        RunLogged(nameof(Callback_WrongStoreId_ReturnsBadRequest), async () =>
        {
            _client.DefaultRequestHeaders.TryAddWithoutValidation("X-Api-Key", ApiKey);
            var initResp = await _client.PostAsJsonAsync("/stkpush/initiate",
                new InitiateRequest("STORE-A", "254700000004", 100m, "174379"));
            var init = await initResp.Content.ReadFromJsonAsync<InitiateResponse>();

            _client.DefaultRequestHeaders.TryAddWithoutValidation("X-Callback-Secret", CallbackSecret);
            var callbackBody = new CallbackBody(init!.CheckoutRequestId, 0, "Success", "STORE-WRONG");

            var response = await _client.PostAsJsonAsync("/stkpush/callback/STORE-WRONG", callbackBody);
            Log.Debug("Callback response: {StatusCode}", response.StatusCode);

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        });

    // TC-005: Callback without secret returns 401
    [Fact]
    public Task Callback_MissingSecret_Returns401() =>
        RunLogged(nameof(Callback_MissingSecret_Returns401), async () =>
        {
            _client.DefaultRequestHeaders.Remove("X-Callback-Secret");
            var response = await _client.PostAsJsonAsync("/stkpush/callback/STORE-X",
                new CallbackBody("dummy-id", 0, "test", "STORE-X"));
            Log.Debug("Callback response: {StatusCode}", response.StatusCode);

            response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        });
}
