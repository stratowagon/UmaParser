namespace UmaParser.MasterData;

internal sealed class MasterCacheFile
{
    public string? SourcePath { get; set; }
    public DateTime? SourceLastWriteUtc { get; set; }
    public DateTime ExportedUtc { get; set; }
    public Dictionary<string, Dictionary<int, string>> Sections { get; set; } = new();

    public Dictionary<string, CachedSkillEntry>? SkillEntries { get; set; }

    /// <summary>Legacy cache format: skill id → <see cref="SkillActivateLotKind"/> name.</summary>
    public Dictionary<string, string>? SkillActivateLot { get; set; }

    /// <summary>team_stadium_raw_score id (as string) → merged master entry.</summary>
    public Dictionary<string, CachedTeamTrialsScore>? TeamTrialsScores { get; set; }

    /// <summary>Legacy cache format: team_stadium_raw_score id (as string) → base score value.</summary>
    public Dictionary<string, int>? TeamTrialsRawScores { get; set; }

    /// <summary>race_instance id (as string) → cached course info for offline use.</summary>
    public Dictionary<string, CachedRaceCourse>? RaceCourses { get; set; }
}

/// <summary>
/// Serializable form of RaceCourseInfo for the master cache / embedded fallback.
/// </summary>
internal sealed class CachedRaceCourse
{
    public string Name { get; set; } = string.Empty;
    public int Distance { get; set; }
    public int Ground { get; set; }
    public int Turn { get; set; }
    public int InOut { get; set; }

    /// <summary><c>race_course_set.id</c>. 0 in caches written before this field existed.</summary>
    public int CourseSetId { get; set; }

    /// <summary><c>race_course_set.race_track_id</c>. 0 in caches written before this field existed.</summary>
    public int RaceTrackId { get; set; }
}

internal sealed class CachedSkillEntry
{
    public string Name { get; set; } = string.Empty;
    public string ActivateLot { get; set; } = nameof(SkillActivateLotKind.Unknown);
}

internal sealed class CachedTeamTrialsScore
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int BaseScore { get; set; }
}