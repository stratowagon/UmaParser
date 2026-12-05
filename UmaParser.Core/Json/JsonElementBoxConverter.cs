using System.Text.Json;
using System.Text.Json.Serialization;

namespace UmaParser.Json;

/// <summary>
/// Keeps <see cref="UmaApiResponse.Data"/> as a <see cref="JsonElement"/>, which is what the
/// reflection serializer returns for <c>object</c>. Source generation cannot emit a contract for
/// <see cref="object"/> itself.
/// </summary>
internal sealed class JsonElementBoxConverter : JsonConverter<object>
{
    public override object? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        return document.RootElement.Clone();
    }

    public override void Write(Utf8JsonWriter writer, object value, JsonSerializerOptions options)
    {
        if (value is JsonElement element)
        {
            element.WriteTo(writer);
            return;
        }

        // The capture path only boxes a JsonElement. Other runtime types are not produced.
        writer.WriteNullValue();
    }
}
