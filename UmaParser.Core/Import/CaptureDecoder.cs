using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace UmaParser.Import;

/// <summary>
/// Lightweight normalization for capture dumps that use compiler-generated backing field
/// property names (e.g. "&lt;RaceType&gt;k__BackingField").
/// </summary>
public static class CaptureDecoder
{
    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Indented = false,
        MaxDepth = 64,
    };

    /// <summary>
    /// Detects capture dumps that use .NET backing-field serialized names (e.g. from certain race export tools)
    /// and rewrites property names of the form "&lt;Name&gt;k__BackingField" to the clean "Name".
    /// This is a lightweight recursive rewrite using JsonDocument so we do not need to define DTOs for
    /// every backing-field-heavy object in very large capture files (full career histories etc.).
    /// Only properties are renamed; values (including huge base64 scenario blobs) are preserved as-is.
    /// </summary>
    public static string NormalizeBackingFieldJson(string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
            return rawJson;

        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            object? cleaned = CleanElement(doc.RootElement);
            // Dictionary<string, object> is not a source-generated contract. This writer keeps the
            // same rules the reflection serializer used here: no indent, relaxed escaping, int64
            // when the number fits, otherwise double, and a max depth of 64.
            using var buffer = new MemoryStream();
            using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
            {
                WriteValue(writer, cleaned);
            }

            return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
        }
        catch
        {
            // If anything goes wrong (malformed, too deep, etc.) just return the original so the
            // normal TT/Fallback path can still run and report a useful error.
            return rawJson;
        }
    }

    private static object? CleanElement(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var obj = new Dictionary<string, object?>(StringComparer.Ordinal);
                foreach (var prop in element.EnumerateObject())
                {
                    string cleanName = CleanPropertyName(prop.Name);
                    obj[cleanName] = CleanElement(prop.Value);
                }
                return obj;

            case JsonValueKind.Array:
                var list = new List<object?>();
                foreach (var item in element.EnumerateArray())
                {
                    list.Add(CleanElement(item));
                }
                return list;

            case JsonValueKind.String:
                return element.GetString();

            case JsonValueKind.Number:
                if (element.TryGetInt64(out long l)) return l;
                if (element.TryGetDouble(out double d)) return d;
                return element.GetRawText();

            case JsonValueKind.True:
                return true;
            case JsonValueKind.False:
                return false;
            case JsonValueKind.Null:
            default:
                return null;
        }
    }

    private static void WriteValue(Utf8JsonWriter writer, object? value)
    {
        switch (value)
        {
            case null:
                writer.WriteNullValue();
                break;
            case string text:
                writer.WriteStringValue(text);
                break;
            case bool flag:
                writer.WriteBooleanValue(flag);
                break;
            case long integer:
                writer.WriteNumberValue(integer);
                break;
            case double number:
                writer.WriteNumberValue(number);
                break;
            case Dictionary<string, object?> obj:
                writer.WriteStartObject();
                foreach (KeyValuePair<string, object?> property in obj)
                {
                    writer.WritePropertyName(property.Key);
                    WriteValue(writer, property.Value);
                }

                writer.WriteEndObject();
                break;
            case List<object?> list:
                writer.WriteStartArray();
                foreach (object? item in list)
                {
                    WriteValue(writer, item);
                }

                writer.WriteEndArray();
                break;
            default:
                throw new NotSupportedException(value.GetType().FullName);
        }
    }

    private static string CleanPropertyName(string name)
    {
        // Common pattern from the provided samples: "<Foo>k__BackingField" or "<Bar>k__BackingField"
        if (name.StartsWith("<") && name.Contains(">k__BackingField"))
        {
            int end = name.IndexOf('>');
            if (end > 1)
                return name.Substring(1, end - 1);
        }
        return name;
    }
}