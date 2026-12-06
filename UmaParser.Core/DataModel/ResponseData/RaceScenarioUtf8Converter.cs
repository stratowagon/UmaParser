using System.Buffers;
using System.Text.Json;
using System.Text.Json.Serialization;
using UmaParser.DataModel.RaceScenario;

namespace UmaParser.DataModel.ResponseData;

/// <summary>
/// Reads <c>race_scenario</c> from the UTF-8 JSON token and decodes it without
/// allocating the base64 string. The parsed blob is held in <see cref="ScenarioDecodeCache"/>
/// until <see cref="ObjectModel.TeamTrialResult"/> takes it. The property itself stays empty.
/// </summary>
internal sealed class RaceScenarioUtf8Converter : JsonConverter<string>
{
    public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null)
        {
            ScenarioDecodeCache.Add(new RaceScenarioData());
            return "";
        }

        if (reader.HasValueSequence)
        {
            int length = (int)reader.ValueSequence.Length;
            byte[] rented = ArrayPool<byte>.Shared.Rent(length);
            try
            {
                reader.ValueSequence.CopyTo(rented);
                ScenarioDecodeCache.Add(RaceScenarioParser.ParseUtf8(rented.AsSpan(0, length)));
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(rented);
            }

            return "";
        }

        if (reader.ValueIsEscaped)
        {
            ScenarioDecodeCache.Add(RaceScenarioParser.Parse(reader.GetString() ?? ""));
            return "";
        }

        ScenarioDecodeCache.Add(RaceScenarioParser.ParseUtf8(reader.ValueSpan));
        return "";
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}
