using Microsoft.Extensions.Logging;

namespace Sellevate.Identity.Tests.Helpers;

/// <summary>Capture what both text and structured sinks receive, including the exception channel.</summary>
internal sealed class RecordingLog
{
    private readonly List<string> _entries = [];

    public string Text => string.Join(Environment.NewLine, _entries);
    public List<Exception> Exceptions { get; } = [];

    public ILogger<T> For<T>() => new Recorder<T>(this);

    private sealed class Recorder<T>(RecordingLog owner) : ILogger<T>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            owner._entries.Add(formatter(state, exception));
            if (state is IEnumerable<KeyValuePair<string, object?>> fields)
            {
                owner._entries.AddRange(fields.Select(field => $"{field.Key}={field.Value}"));
            }

            if (exception is not null)
            {
                owner.Exceptions.Add(exception);
            }
        }
    }
}
