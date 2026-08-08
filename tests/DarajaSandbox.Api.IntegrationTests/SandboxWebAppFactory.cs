using DarajaSandbox.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Testcontainers.MsSql;

namespace DarajaSandbox.Api.IntegrationTests;

public class SandboxWebAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private static readonly ILogger Log = Serilog.Log.ForContext<SandboxWebAppFactory>();

    private readonly MsSqlContainer _db = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .WithPassword("YourStrong@Passw0rd")
        .Build();

    public async Task InitializeAsync()
    {
        Log.Information("Starting MsSql test container");
        try
        {
            await _db.StartAsync();
            Log.Information("MsSql test container started: {ConnectionString}", _db.GetConnectionString());
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to start MsSql test container");
            throw;
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            // Replace real DB with Testcontainers instance
            var descriptor = services.SingleOrDefault(d =>
                d.ServiceType == typeof(DbContextOptions<SandboxDbContext>));
            if (descriptor != null) services.Remove(descriptor);

            services.AddDbContext<SandboxDbContext>(opts =>
                opts.UseSqlServer(_db.GetConnectionString()));

            // Migrate
            Log.Information("Applying EF Core migrations to test database");
            try
            {
                var sp = services.BuildServiceProvider();
                using var scope = sp.CreateScope();
                scope.ServiceProvider.GetRequiredService<SandboxDbContext>().Database.Migrate();
                Log.Information("Migrations applied successfully");
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to apply migrations to test database");
                throw;
            }
        });
    }

    public new async Task DisposeAsync()
    {
        Log.Information("Disposing MsSql test container");
        await _db.DisposeAsync();
    }
}
