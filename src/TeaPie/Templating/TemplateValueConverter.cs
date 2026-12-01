using System.Text.Json;
using Fluid.Values;
using Newtonsoft.Json.Linq;
using TeaPie.Json;

namespace TeaPie.Templating;

internal static class TemplateValueConverter
{
    public static object? Convert(object? value) => value switch
    {
        CaseInsensitiveExpandoObject expando => expando.Properties,
        JValue { Value: DateTime or DateTimeOffset } jsonDate => new TeaPieFormattedValue(jsonDate.Value),
        DateTime or DateTimeOffset or DateOnly or TimeOnly => new TeaPieFormattedValue(value),
        JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } => NilValue.Instance,
        JsonElement element => FromJsonElement(element),
        _ => null
    };

    private static object? FromJsonElement(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Number => element.TryGetDecimal(out var number) ? number : element.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Array => element.EnumerateArray().Select(FromJsonElement).ToList(),
        JsonValueKind.Object => element.EnumerateObject()
            .ToDictionary(property => property.Name, property => FromJsonElement(property.Value)),
        _ => null
    };

    private sealed class TeaPieFormattedValue(object value)
        : ObjectValueBase(value is DateOnly date ? date.ToDateTime(TimeOnly.MinValue) : value)
    {
        private readonly string _text = value.ToString() ?? string.Empty;

        public override string ToStringValue() => _text;
    }
}
