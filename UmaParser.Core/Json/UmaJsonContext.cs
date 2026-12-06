using System.Text.Json.Serialization;
using UmaParser.DataModel.ResponseData;
using UmaParser.MasterData;
using UmaParser.Settings;

namespace UmaParser.Json;

/// <summary>
/// Source-generated contracts for the JSON Core actually reads and writes.
/// Options match <see cref="JsonSerializerDefaults"/>: exact property names
/// (<see cref="JsonPropertyNameAttribute"/>), case-sensitive match, strict numbers.
/// <see cref="UmaApiResponseConverter"/> is listed so a top-level
/// <see cref="UmaApiResponse"/> still strips headers and detects Team Trials.
/// </summary>
[JsonSourceGenerationOptions(
    GenerationMode = JsonSourceGenerationMode.Default,
    Converters = new[] { typeof(UmaApiResponseConverter) })]
[JsonSerializable(typeof(UmaApiResponse))]
[JsonSerializable(typeof(TeamRaceData))]
[JsonSerializable(typeof(FallbackUmaApiResponse))]
[JsonSerializable(typeof(MasterCacheFile))]
[JsonSerializable(typeof(UiPreferences))]
internal partial class UmaJsonContext : JsonSerializerContext
{
}
