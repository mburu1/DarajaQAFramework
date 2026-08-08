using System.Runtime.CompilerServices;
using Serilog;

namespace DarajaSandbox.Api.IntegrationTests;

internal static class TestLogging
{
    // Runs once when the test assembly loads, before any test executes.
    [ModuleInitializer]
    public static void Initialize()
    {
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .Enrich.FromLogContext()
            .WriteTo.Console()
            .WriteTo.File(
                Path.Combine(ProjectDirectory(), "Logs", "tests-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14)
            .CreateLogger();
    }

    // [CallerFilePath] resolves to this file's on-disk source path at compile
    // time, so the log path always lands in the project folder regardless of
    // where the test run's working/output directory happens to be.
    private static string ProjectDirectory([CallerFilePath] string sourceFilePath = "") =>
        Path.GetDirectoryName(sourceFilePath)!;
}
