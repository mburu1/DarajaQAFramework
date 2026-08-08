namespace DarajaSandbox.Api.Middleware;

/// <summary>
/// Validates that callback requests carry the expected X-Callback-Secret header.
/// Demonstrates security/authentication awareness in QA context.
/// </summary>
public class SignatureValidationMiddleware(RequestDelegate next, IConfiguration config)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments("/stkpush/callback"))
        {
            var expected = config["Sandbox:SharedSecret"];
            if (!context.Request.Headers.TryGetValue("X-Callback-Secret", out var secret)
                || secret != expected)
            {
                context.Response.StatusCode = 401;
                await context.Response.WriteAsJsonAsync(new { error = "Unauthorized callback." });
                return;
            }
        }

        await next(context);
    }
}