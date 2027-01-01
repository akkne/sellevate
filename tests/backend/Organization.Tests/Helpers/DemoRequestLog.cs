using Microsoft.Extensions.Logging;

namespace Sellevate.Organization.Tests.Helpers;

/// <summary>Capture rendered text, structured field values and exceptions as a log sink would.</summary>
internal sealed class DemoRequestLog<T> : ILogger<T>
{
    public List<string> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        var fields = state is IEnumerable<KeyValuePair<string, object?>> properties
            ? string.Join(" ", properties.Select(field => $"{field.Key}={field.Value}"))
            : string.Empty;
        Entries.Add($"{logLevel} {formatter(state, exception)} {fields} {exception}");
    }
}
