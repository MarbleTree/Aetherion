using System.Text;
using System.Text.Json;
using Aetherion.Research.Fingerprinting;

namespace Aetherion.Research.Configuration;

public sealed record CanonicalJsonConfiguration
{
    public static CanonicalJsonConfiguration Empty { get; } = new("{}");

    public CanonicalJsonConfiguration(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using JsonDocument document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 });
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("Configuration JSON must have an object at its root.", nameof(json));
        }

        StringBuilder canonical = new();
        AppendElement(canonical, document.RootElement);
        CanonicalJson = canonical.ToString();
    }

    public string CanonicalJson { get; }

    private static void AppendElement(StringBuilder builder, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                AppendObject(builder, element);
                break;
            case JsonValueKind.Array:
                AppendArray(builder, element);
                break;
            case JsonValueKind.String:
                CanonicalJsonEncoding.AppendStringLiteral(builder, element.GetString()!);
                break;
            case JsonValueKind.Number:
                builder.Append(CanonicalJsonEncoding.NormalizeNumber(element.GetRawText()));
                break;
            case JsonValueKind.True:
                builder.Append("true");
                break;
            case JsonValueKind.False:
                builder.Append("false");
                break;
            case JsonValueKind.Null:
                builder.Append("null");
                break;
            default:
                throw new ArgumentException("Configuration contains an unsupported JSON value.");
        }
    }

    private static void AppendObject(StringBuilder builder, JsonElement element)
    {
        List<JsonProperty> properties = [];
        HashSet<string> names = new(StringComparer.Ordinal);
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (!names.Add(property.Name))
            {
                throw new ArgumentException($"Configuration object contains duplicate property '{property.Name}'.");
            }

            properties.Add(property);
        }

        properties.Sort(static (left, right) => StringComparer.Ordinal.Compare(left.Name, right.Name));
        builder.Append('{');
        for (int index = 0; index < properties.Count; index++)
        {
            if (index > 0)
            {
                builder.Append(',');
            }

            CanonicalJsonEncoding.AppendStringLiteral(builder, properties[index].Name);
            builder.Append(':');
            AppendElement(builder, properties[index].Value);
        }

        builder.Append('}');
    }

    private static void AppendArray(StringBuilder builder, JsonElement element)
    {
        builder.Append('[');
        bool first = true;
        foreach (JsonElement value in element.EnumerateArray())
        {
            if (!first)
            {
                builder.Append(',');
            }

            AppendElement(builder, value);
            first = false;
        }

        builder.Append(']');
    }
}