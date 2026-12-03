using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StockFlow.BusinessLogic;
using StockFlow.BusinessLogic.Products;
using Xunit;

namespace StockFlow.Tests;

[Collection("Process configuration")]
public sealed class LoggingTests : IDisposable
{
    private const string Variable = "STOCKFLOW_Logging__Directory";
    private const string Valid = "Host=127.0.0.1;Port=1;Database=stockflow_test;Username=unit_test;Pooling=false";
    private readonly string? _previousVariable = Environment.GetEnvironmentVariable(Variable);
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "stockflow-logging-" + Guid.NewGuid());

    public LoggingTests()
    {
        Directory.CreateDirectory(_directory);
        Environment.SetEnvironmentVariable(Variable, null);
    }

    [Fact]
    public void TypedLoggerResolvesFromStockFlowContainer()
    {
        using var provider = new ServiceCollection()
            .AddStockFlow(Configuration(new() { ["ConnectionStrings:StockFlow"] = Valid }))
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });

        Assert.NotNull(provider.GetRequiredService<ILogger<CategoryService>>());
        Assert.NotNull(provider.GetRequiredService<ILoggerFactory>());
    }

    [Fact]
    public void RegisteredLoggerFactoryIsKept()
    {
        using var factory = LoggerFactory.Create(_ => { });
        using var provider = new ServiceCollection()
            .AddSingleton(factory)
            .AddStockFlow(Configuration(new() { ["ConnectionStrings:StockFlow"] = Valid }))
            .BuildServiceProvider();

        Assert.Same(factory, provider.GetRequiredService<ILoggerFactory>());
    }

    [Fact]
    public void DirectoryIsReadFromConfiguration()
    {
        var configured = Path.Combine(_directory, "from-config");
        Assert.Equal(configured, StockFlowLogging.ResolveDirectory(
            Configuration(new() { [StockFlowLogging.DirectoryKey] = configured })));
    }

    [Fact]
    public void DirectoryIsReadFromAppSettingsJson()
    {
        var configured = Path.Combine(_directory, "from-json");
        File.WriteAllText(Path.Combine(_directory, "appsettings.json"),
            JsonSerializer.Serialize(new { Logging = new { Directory = configured } }));
        var config = StockFlowConfiguration.Load(_directory);
        using var lifetime = config as IDisposable;

        Assert.Equal(configured, StockFlowLogging.ResolveDirectory(config));
    }

    [Fact]
    public void EnvironmentVariableOverridesAppSettingsJson()
    {
        var fromEnvironment = Path.Combine(_directory, "from-environment");
        File.WriteAllText(Path.Combine(_directory, "appsettings.json"),
            JsonSerializer.Serialize(new { Logging = new { Directory = Path.Combine(_directory, "from-json") } }));
        Environment.SetEnvironmentVariable(Variable, fromEnvironment);
        var config = StockFlowConfiguration.Load(_directory);
        using var lifetime = config as IDisposable;

        Assert.Equal(fromEnvironment, StockFlowLogging.ResolveDirectory(config));
    }

    [Fact]
    public void EnvironmentVariableIsUsedWhenConfigurationCouldNotBeLoaded()
    {
        var fromEnvironment = Path.Combine(_directory, "fallback");
        Environment.SetEnvironmentVariable(Variable, fromEnvironment);

        Assert.Equal(fromEnvironment, StockFlowLogging.ResolveDirectory(null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void LocalAppDataIsUsedWithoutSetting(string? configured)
    {
        var expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StockFlow", "logs");

        Assert.Equal(expected, StockFlowLogging.DefaultDirectory);
        Assert.Equal(expected, StockFlowLogging.ResolveDirectory(
            Configuration(new() { [StockFlowLogging.DirectoryKey] = configured })));
        Assert.Equal(expected, StockFlowLogging.ResolveDirectory(null));
    }

    [Fact]
    public void FakeLoggerRecordsLevelFormattedMessageAndException()
    {
        var logger = new FakeLogger<CategoryService>();
        var error = new InvalidOperationException("test");

        logger.LogInformation("Категорію {CategoryId} видалено", 7);
        logger.LogError(error, "Збій");

        Assert.Collection(logger.Entries,
            entry =>
            {
                Assert.Equal(LogLevel.Information, entry.Level);
                Assert.Equal("Категорію 7 видалено", entry.Message);
                Assert.Null(entry.Exception);
            },
            entry =>
            {
                Assert.Equal(LogLevel.Error, entry.Level);
                Assert.Same(error, entry.Exception);
            });
        Assert.Single(logger.At(LogLevel.Error));
    }

    private static IConfiguration Configuration(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(Variable, _previousVariable);
        Directory.Delete(_directory, recursive: true);
    }
}
