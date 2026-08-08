using DarajaSandbox.Api.Data;
using DarajaSandbox.Api.Middleware;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Events;

var builder = WebApplication.CreateBuilder(args);

// preserveStaticLogger: true — this host may run in-process inside the
// integration test assembly (via WebApplicationFactory), which has its own
// Serilog.Log.Logger writing to its own Logs folder. Without this, whichever
// UseSerilog() call runs last would clobber the other's global logger.
builder.Host.UseSerilog((context, configuration) => configuration
    .MinimumLevel.Verbose()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Information)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File(
        Path.Combine(context.HostingEnvironment.ContentRootPath, "Logs", "api-.log"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 14),
    preserveStaticLogger: true);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddDbContext<SandboxDbContext>(opts =>
    opts.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

var app = builder.Build();

app.UseSerilogRequestLogging();

var logger = app.Services.GetRequiredService<ILogger<Program>>();

try
{
    // Auto-migrate on startup (sandbox only)
    using (var scope = app.Services.CreateScope())
    {
        scope.ServiceProvider.GetRequiredService<SandboxDbContext>().Database.Migrate();
    }

    app.UseMiddleware<SignatureValidationMiddleware>();
    app.MapControllers();

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
        app.MapScalarApiReference(opts =>
        {
            opts.Title = "Daraja Sandbox API";
            opts.Theme = ScalarTheme.DeepSpace;
        });
        app.MapGet("/", () => Results.Redirect("/scalar"));
    }

    app.Run();
}
catch (Exception ex)
{
    logger.LogCritical(ex, "Host terminated unexpectedly");
    throw;
}

// Required for WebApplicationFactory in integration tests
public partial class Program { }
