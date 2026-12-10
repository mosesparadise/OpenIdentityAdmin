using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace IdentityPlatform.Host.Tests.Features.Samples;

/// <summary>Observes only the sample's fixed diagnostic event and rejects any additional structured or rendered data.</summary>
internal sealed class SampleCallbackLog : ILoggerProvider, ILogger
{
    private const string Category = "IdentityPlatform.Sample.Client.Callback";
    private const string Field = "Rejection";
    private const string FormatField = "{OriginalFormat}";
    private const string Template = "Sample callback reported {Rejection}.";
    private static readonly System.Text.CompositeFormat Rendered = System.Text.CompositeFormat.Parse("Sample callback reported {0}.");
    private const int EventNumber = 2401;
    private const int FieldCount = 2;
    private readonly List<string> entries = [];
    private bool unexpected;

    /// <summary>Observes only the sample diagnostic category while other framework events retain their normal filters.</summary>
    public ILogger CreateLogger(string categoryName) => categoryName == Category ? this : NullLogger.Instance;
    /// <summary>Does not retain request scopes or their state.</summary>
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    /// <summary>Accepts candidate records so the asserted level is observed rather than filtered by this fixture.</summary>
    public bool IsEnabled(LogLevel level) => true;
    /// <summary>Owns only in-memory category names and has no external logging sink to close.</summary>
    public void Dispose()
    {
    }

    /// <summary>Retains an enum name only after checking the event, template, arguments, exception and rendered text.</summary>
    public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> format)
    {
        if (id.Id == EventNumber && level == LogLevel.Warning && exception is null &&
            state is IReadOnlyList<KeyValuePair<string, object?>> { Count: FieldCount } fields &&
            fields[0] is { Key: Field, Value: Enum category } && fields[1] is { Key: FormatField, Value: Template } &&
            format(state, exception) == string.Format(CultureInfo.InvariantCulture, Rendered, category))
        {
            entries.Add(category.ToString());
        }
        else
        {
            unexpected = true;
        }
    }

    /// <summary>Requires exactly the expected events since the last check without retaining request or error inputs.</summary>
    internal void Require(params string[] expected)
    {
        Assert.False(unexpected);
        Assert.Equal(expected, entries);
        entries.Clear();
    }
}
