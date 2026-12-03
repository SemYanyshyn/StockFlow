using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace StockFlow.BusinessLogic;

public static class StockFlowLogging
{
    public const string DirectoryKey = "Logging:Directory";
    public const string FilePrefix = "stockflow-";
    public const int RetainedFileCount = 14;

    public static string DefaultDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StockFlow", "logs");

    public static string ResolveDirectory(IConfiguration? configuration)
    {
        configuration ??= new ConfigurationBuilder().AddEnvironmentVariables(prefix: "STOCKFLOW_").Build();
        var configured = configuration[DirectoryKey];
        return string.IsNullOrWhiteSpace(configured)
            ? DefaultDirectory
            : Path.GetFullPath(Environment.ExpandEnvironmentVariables(configured.Trim()));
    }

    public static IServiceCollection AddStockFlowLogging(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.AddLogging();
    }
}
