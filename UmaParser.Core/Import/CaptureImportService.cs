using System.Diagnostics;
using System.Text;
using System.Text.Json;
using UmaParser.DataModel.RaceScenario;
using UmaParser.DataModel.ResponseData;
using UmaParser.Json;
using UmaParser.ObjectModel;

namespace UmaParser.Import;

/// <summary>
/// Imports capture JSON already in memory. A desktop shell reads the file first
/// (<c>CaptureFileImport.TryImportPath</c> in UmaParser.Core.Desktop). A browser host passes
/// the file name and the UTF-8 bytes.
/// </summary>
public static class CaptureImportService
{
    public static CaptureImportResult TryImport(
        string fileName,
        string? jsonText = null)
    {
        if (string.IsNullOrWhiteSpace(jsonText))
        {
            return Failed(fileName, ImportStatus.EmptyContent, "No JSON content provided.");
        }

        return TryImportUtf8(fileName, Encoding.UTF8.GetBytes(jsonText), jsonText);
    }

    /// <summary>
    /// Imports UTF-8 capture bytes. Team Trials are bound from this span, so the caller
    /// does not have to allocate a string for the whole file.
    /// </summary>
    public static CaptureImportResult TryImport(string fileName, byte[] utf8Json) =>
        TryImportUtf8(fileName, utf8Json, jsonText: null);

    private static CaptureImportResult TryImportUtf8(string fileName, ReadOnlySpan<byte> utf8Json, string? jsonText)
    {
        if (utf8Json.IsEmpty || IsUtf8Whitespace(utf8Json))
        {
            return Failed(fileName, ImportStatus.EmptyContent, "No JSON content provided.");
        }

        if (RootLooksLikeTeamTrial(utf8Json))
        {
            try
            {
                ScenarioDecodeCache.Begin();
                ImportPhaseTiming.ScenarioMark scenarioBefore = ImportPhaseTiming.MarkScenario();
                long started = Stopwatch.GetTimestamp();
                TeamRaceData? team = JsonSerializer.Deserialize(utf8Json, UmaJsonContext.Default.TeamRaceData);
                ImportPhaseTiming.AddJsonBind(Stopwatch.GetElapsedTime(started) - ImportPhaseTiming.ScenarioSince(scenarioBefore));
                if (team != null && team.RaceResultArray.Count > 0)
                {
                    return Success(fileName, new TeamTrialResult(team));
                }

                ScenarioDecodeCache.Clear();
            }
            catch (Exception ex)
            {
                ScenarioDecodeCache.Clear();
                return Failed(fileName, ImportStatus.InvalidFormat, ex.Message);
            }
        }

        string json = jsonText ?? Encoding.UTF8.GetString(utf8Json);

        // Headered responses and anything that is not a root Team Trials payload.
        UmaApiResponse? response;
        try
        {
            response = JsonSerializer.Deserialize(json, UmaJsonContext.Default.UmaApiResponse);
        }
        catch (Exception ex)
        {
            return Failed(fileName, ImportStatus.InvalidFormat, ex.Message);
        }

        if (response != null && response is not FallbackUmaApiResponse)
        {
            return Success(fileName, response);
        }

        // Not a recognized Uma API / Team Trials shape. Check for single-race capture dumps
        // (Champions Meeting, Room Match, Practice Room etc.). These often use compiler-generated
        // backing field names and contain exactly one race's worth of data + a SimDataBase64 blob.
        bool looksLikeSingleRace =
            json.Contains("SimDataBase64", StringComparison.OrdinalIgnoreCase) ||
            json.Contains("<SimDataBase64>", StringComparison.OrdinalIgnoreCase) ||
            json.Contains("\"RaceType\"", StringComparison.OrdinalIgnoreCase) ||
            json.Contains("<RaceType>", StringComparison.OrdinalIgnoreCase);

        if (looksLikeSingleRace)
        {
            string normalized = CaptureDecoder.NormalizeBackingFieldJson(json);

            // Lightweight extraction of the bits we actually need (the huge history objects in these
            // dumps make a full POCO model painful; we only care about the sim blob + horse roster + conditions).
            string? simBase64 = TryGetSimDataBase64(normalized);
            string? raceType = TryGetSingleRaceType(normalized);

            if (!string.IsNullOrWhiteSpace(simBase64))
            {
                return new CaptureImportResult
                {
                    FileName = fileName,
                    Status = ImportStatus.Success,
                    IsSingleRace = true,
                    SingleRaceNormalizedJson = normalized,
                    SingleRaceSimDataBase64 = simBase64,
                    SingleRaceType = raceType ?? "SingleRace",
                    ResponseTypeName = "SingleRaceCapture",
                };
            }

            // We saw the shape but couldn't find the required sim blob — treat as unsupported for now
            // so the user gets feedback instead of a silent skip.
            return new CaptureImportResult
            {
                FileName = fileName,
                Status = ImportStatus.UnsupportedType,
                SingleRaceNormalizedJson = normalized,
                ErrorMessage = "Single-race capture shape detected but no usable SimDataBase64 / race scenario found.",
                ResponseTypeName = "SingleRaceCapture (no scenario)",
            };
        }

        // Truly unknown / fallback.
        string fallbackType = response?.GetType().Name ?? "unknown";
        return new CaptureImportResult
        {
            FileName = fileName,
            Status = ImportStatus.UnsupportedType,
            Response = response,
            ResponseTypeName = fallbackType,
            ErrorMessage = "Unrecognized API response shape.",
        };
    }

    private static string? TryGetSimDataBase64(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            // After normalization the property is "SimDataBase64" (or still the original if normalize didn't touch it).
            if (TryGetStringPropertyRecursive(doc.RootElement, "SimDataBase64", out string? val) && !string.IsNullOrWhiteSpace(val))
                return val;

            // Fallback: the TT-style name in case a future capture mixes shapes
            if (TryGetStringPropertyRecursive(doc.RootElement, "race_scenario", out string? val2) && !string.IsNullOrWhiteSpace(val2))
                return val2;

            return null;
        }
        catch
        {
            return null;
        }
    }

    private static string? TryGetSingleRaceType(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (TryGetStringPropertyRecursive(doc.RootElement, "RaceType", out string? t) && !string.IsNullOrWhiteSpace(t))
                return t;
            return null;
        }
        catch
        {
            return null;
        }
    }

    private static bool TryGetStringPropertyRecursive(JsonElement element, string name, out string? value)
    {
        value = null;
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in element.EnumerateObject())
            {
                if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    if (prop.Value.ValueKind == JsonValueKind.String)
                    {
                        value = prop.Value.GetString();
                        return true;
                    }
                }

                if (TryGetStringPropertyRecursive(prop.Value, name, out value))
                    return true;
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                if (TryGetStringPropertyRecursive(item, name, out value))
                    return true;
            }
        }
        return false;
    }

    private static CaptureImportResult Success(string fileName, UmaApiResponse response) =>
        new()
        {
            FileName = fileName,
            Status = ImportStatus.Success,
            Response = response,
            ResponseTypeName = response.GetType().Name,
        };

    private static bool RootLooksLikeTeamTrial(ReadOnlySpan<byte> utf8)
    {
        ReadOnlySpan<byte> marker = "\"race_start_params_array\""u8;
        int limit = Math.Min(utf8.Length, 8192);
        return utf8.Slice(0, limit).IndexOf(marker) >= 0;
    }

    private static bool IsUtf8Whitespace(ReadOnlySpan<byte> utf8)
    {
        foreach (byte value in utf8)
        {
            if (value is not ((byte)' ' or (byte)'\n' or (byte)'\r' or (byte)'\t'))
            {
                return false;
            }
        }

        return true;
    }

    private static CaptureImportResult Failed(string fileName, ImportStatus status, string? message) =>
        new()
        {
            FileName = fileName,
            Status = status,
            ErrorMessage = message,
        };
}