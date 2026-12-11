using System.IO;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;
using Serilog.Extensions.Logging;
using StockFlow.BusinessLogic;

namespace StockFlow.UI;

public static class FileLogging
{
    private const string OutputTemplate =
        "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}";

    public static ILoggerFactory Create(string directory, out string actualDirectory)
    {
        actualDirectory = EnsureDirectory(directory) ?? EnsureDirectory(StockFlowLogging.DefaultDirectory) ?? directory;
        var logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .Enrich.FromLogContext()
            .WriteTo.File(
                Path.Combine(actualDirectory, StockFlowLogging.FilePrefix + ".log"),
                restrictedToMinimumLevel: LogEventLevel.Information,
                outputTemplate: OutputTemplate,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: StockFlowLogging.RetainedFileCount,
                shared: true)
            .CreateLogger();
        return new SerilogLoggerFactory(logger, dispose: true);
    }

    private static string? EnsureDirectory(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            return directory;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}

public sealed record FileLoggingDirectory(string Path);
