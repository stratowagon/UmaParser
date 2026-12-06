using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using UmaParser.DataModel.RaceScenario;
using UmaParser.Import;
using UmaParser.Json;
using UmaParser.ObjectModel;

namespace UmaParser.DataModel.ResponseData
{
    /// <summary>
    /// Polymorphic converter that automatically normalizes both:
    ///   - Full responses with headers (old CE Lua capture)
    ///   - Headerless responses (new horseACT hook)
    /// </summary>
    public class UmaApiResponseConverter : JsonConverter<UmaApiResponse>
    {
        public override UmaApiResponse? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            long scanStarted = Stopwatch.GetTimestamp();
            using JsonDocument document = JsonDocument.ParseValue(ref reader);
            ImportPhaseTiming.AddJsonScan(Stopwatch.GetElapsedTime(scanStarted));
            JsonElement root = document.RootElement;

            // Normalize: if there's a "data" property, use only its content (strip headers)
            // Otherwise, use the entire JSON (headerless capture)
            JsonElement payload = root;

            if (root.TryGetProperty("data", out JsonElement dataElement))
            {
                payload = dataElement;
            }

            // Deserialize the element in place. GetRawText would copy the race_scenario blobs
            // into a second string before the serializer reads them again.
            if (IsTeamTrialResponse(payload))
            {
                ScenarioDecodeCache.Begin();
                ImportPhaseTiming.ScenarioMark scenarioBefore = ImportPhaseTiming.MarkScenario();
                long started = Stopwatch.GetTimestamp();
                TeamRaceData? teamData = JsonSerializer.Deserialize(payload, UmaJsonContext.Default.TeamRaceData);
                ImportPhaseTiming.AddJsonBind(Stopwatch.GetElapsedTime(started) - ImportPhaseTiming.ScenarioSince(scenarioBefore));
                if (teamData != null && teamData.RaceResultArray.Count > 0)
                {
                    return new TeamTrialResult(teamData);
                }

                ScenarioDecodeCache.Clear();
            }

            // Fallback for unknown response types.
            long fallbackStarted = Stopwatch.GetTimestamp();
            FallbackUmaApiResponse? fallback = JsonSerializer.Deserialize(payload, UmaJsonContext.Default.FallbackUmaApiResponse);
            ImportPhaseTiming.AddJsonBind(Stopwatch.GetElapsedTime(fallbackStarted));
            return fallback;
        }

        private static bool IsTeamTrialResponse(JsonElement element)
        {
            // Your existing detection heuristic
            return element.TryGetProperty("race_start_params_array", out _);
        }

        public override void Write(Utf8JsonWriter writer, UmaApiResponse value, JsonSerializerOptions options)
        {
            // Use the concrete contract. Serializing through `options` would call this converter again.
            switch (value)
            {
                case TeamTrialResult trial when trial.Data is { } data:
                    JsonSerializer.Serialize(writer, data, UmaJsonContext.Default.TeamRaceData);
                    break;
                case FallbackUmaApiResponse:
                    JsonSerializer.Serialize(writer, value, UmaJsonContext.Default.FallbackUmaApiResponse);
                    break;
                default:
                    writer.WriteStartObject();
                    writer.WriteEndObject();
                    break;
            }
        }
    }
}