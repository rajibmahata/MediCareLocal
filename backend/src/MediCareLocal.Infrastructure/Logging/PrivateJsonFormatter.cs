using Serilog.Events;
using Serilog.Formatting;
using Serilog.Formatting.Compact;
using Serilog.Parsing;

namespace MediCareLocal.Infrastructure.Logging;

/// <summary>
/// Writes one line of JSON for each log event, without personal data. It works on the finished
/// event, so nothing can add a field after the filter.
/// </summary>
internal sealed class PrivateJsonFormatter : ITextFormatter
{
    private readonly RenderedCompactJsonFormatter _json = new();
    private readonly MessageTemplateParser _parser = new();

    public void Format(LogEvent logEvent, TextWriter output) => _json.Format(Clean(logEvent), output);

    private LogEvent Clean(LogEvent original)
    {
        // Only a text that was put together by hand has values in its template.
        var text = PersonalData.RemoveFrom(original.MessageTemplate.Text);
        var template = text == original.MessageTemplate.Text ? original.MessageTemplate : _parser.Parse(text);
        var exception = original.Exception is null ? null : new CleanException(original.Exception);
        var properties = original.Properties
            .Where(property => !PersonalData.IsPersonalField(property.Key))
            .Select(property => new LogEventProperty(property.Key, Clean(property.Value)));

        return original is { TraceId: { } traceId, SpanId: { } spanId }
            ? new LogEvent(original.Timestamp, original.Level, exception, template, properties, traceId, spanId)
            : new LogEvent(original.Timestamp, original.Level, exception, template, properties);
    }

    private static LogEventPropertyValue Clean(LogEventPropertyValue value) => value switch
    {
        ScalarValue scalar => CleanScalar(scalar),
        SequenceValue sequence => new SequenceValue(sequence.Elements.Select(Clean)),
        StructureValue structure => new StructureValue(
            structure.Properties
                .Where(property => !PersonalData.IsPersonalField(property.Name))
                .Select(property => new LogEventProperty(property.Name, Clean(property.Value))),
            structure.TypeTag),
        DictionaryValue dictionary => new DictionaryValue(
            dictionary.Elements
                .Where(element => !PersonalData.IsPersonalField($"{element.Key.Value}"))
                .Select(element => KeyValuePair.Create(CleanScalar(element.Key), Clean(element.Value)))
                .DistinctBy(element => element.Key.Value)),
        _ => new ScalarValue(PersonalData.Removed),
    };

    private static ScalarValue CleanScalar(ScalarValue scalar) => scalar.Value switch
    {
        null or bool or Enum or DateTime or DateTimeOffset or TimeSpan or Guid => scalar,
        long or ulong or decimal or double when PersonalData.IsPersonalNumber((IFormattable)scalar.Value) => new(PersonalData.Removed),
        ValueType => scalar,
        _ => new(PersonalData.RemoveFrom($"{scalar.Value}")),
    };

    private sealed class CleanException(Exception original) : Exception
    {
        public override string ToString() => PersonalData.RemoveFrom(original);
    }
}
