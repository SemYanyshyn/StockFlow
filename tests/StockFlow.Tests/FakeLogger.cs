using Microsoft.Extensions.Logging;

namespace StockFlow.Tests;

public sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);

public sealed class FakeLogger<T> : ILogger<T>
{
    private readonly List<LogEntry> _entries = new();

    public IReadOnlyList<LogEntry> Entries => _entries;

    public IEnumerable<LogEntry> At(LogLevel level) => _entries.Where(entry => entry.Level == level);

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);
        _entries.Add(new LogEntry(logLevel, formatter(state, exception), exception));
    }
}
