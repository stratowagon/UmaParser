using UmaParser.MasterData;

namespace UmaParser.Analysis;

/// <summary>
/// One physical course: a <c>race_course_set</c> row.
/// Several <c>race_instance</c> ids share one course set. A Tracks row is one course, not one instance.
/// </summary>
public readonly record struct TrackCourse(
    int CourseSetId,
    int RaceTrackId,
    string Name,
    int Distance,
    int Ground,
    int Turn,
    int InOut)
{
    /// <summary>No master row for this <c>race_instance_id</c>.</summary>
    public static TrackCourse Unknown { get; } = new(0, 0, "Unknown", 0, 0, 0, 0);

    public static TrackCourse From(RaceCourseInfo info) => new(
        info.CourseSetId,
        info.RaceTrackId,
        info.Name,
        info.Distance,
        info.Ground,
        info.Turn,
        info.InOut);

    /// <summary>
    /// Course fields copied off a Champions Meet, Room Match, Practice, or career capture.
    /// Those files carry <c>raceCourseSet</c> directly, including its id.
    /// </summary>
    public static TrackCourse Capture(
        int courseSetId,
        int raceTrackId,
        string? name,
        int distance,
        int ground,
        int turn,
        int inOut) =>
        new(courseSetId, raceTrackId, name ?? "", distance, ground, turn, inOut);

    /// <summary>
    /// A positive course set id is the course. Without one (the embedded fallback until
    /// ExportFallback is re-run, or an older cache) the master fields still separate layouts.
    /// Inout stays in that key even when it is missing, so two layouts are not folded back
    /// into name + distance.
    /// </summary>
    internal TrackCourseKey Key => CourseSetId > 0
        ? new TrackCourseKey(CourseSetId, "", 0, 0, 0, 0, 0)
        : new TrackCourseKey(0, Name ?? "", Distance, Ground, Turn, InOut, RaceTrackId);
}

/// <summary>One uma appearance on a known course.</summary>
public readonly record struct TrackSample(RaceAppearance Appearance, TrackCourse Course);

internal readonly record struct TrackCourseKey(
    int CourseSetId,
    string Name,
    int Distance,
    int Ground,
    int Turn,
    int InOut,
    int RaceTrackId);

/// <summary>
/// Labels for Tracks rows. A name + distance that appears once stays plain.
/// When several courses share it, the suffix is the course's own inout
/// (<c>1</c> neither, <c>2</c> inner, <c>3</c> outer, <c>4</c> outer-inner).
/// Turf/Dirt is added only when inout does not already make the labels unique.
/// A missing inout is not treated as "the same layout": the course set id
/// (or another remaining field) keeps the rows apart.
/// </summary>
internal static class TrackCourseLabels
{
    public static IReadOnlyDictionary<TrackCourseKey, string> Assign(IReadOnlyList<TrackCourse> courses)
    {
        var labels = new Dictionary<TrackCourseKey, string>();
        foreach (IGrouping<(string Name, int Distance), TrackCourse> group in courses.GroupBy(course => (course.Name, course.Distance)))
        {
            TrackCourse[] members = group.ToArray();
            foreach (TrackCourse course in members)
            {
                labels[course.Key] = Label(course, members);
            }
        }

        return labels;
    }

    private static string Label(TrackCourse course, IReadOnlyList<TrackCourse> group)
    {
        if (group.Count == 1)
        {
            return course.Name;
        }

        string? inout = InOutToken(course);
        if (group.Count(other => InOutToken(other) == inout) == 1)
        {
            return Format(course.Name, inout);
        }

        string? ground = GroundToken(course);
        if (group.Count(other => InOutToken(other) == inout && GroundToken(other) == ground) == 1)
        {
            return Format(course.Name, inout, ground);
        }

        bool groundHelps = group
            .Where(other => InOutToken(other) == inout)
            .Select(GroundToken)
            .Distinct()
            .Count() > 1;
        return Format(course.Name, inout, groundHelps ? ground : null, FallbackToken(course));
    }

    /// <summary>
    /// <c>race_course_set.inout</c>: 1 is a course with no inner/outer split, 2 inner, 3 outer, 4 outer-inner.
    /// 0 means the field was not in the master row.
    /// </summary>
    private static string? InOutToken(TrackCourse course) => course.InOut switch
    {
        0 => null,
        1 => null,
        2 => "inner",
        3 => "outer",
        4 => "outer-inner",
        _ => "layout " + course.InOut,
    };

    private static string? GroundToken(TrackCourse course) => course.Ground switch
    {
        1 => "Turf",
        2 => "Dirt",
        _ => null,
    };

    private static string FallbackToken(TrackCourse course)
    {
        if (course.CourseSetId > 0)
        {
            return "course " + course.CourseSetId;
        }

        // Course set id is what master.mdb and a fresh ExportFallback carry. Without it,
        // whatever is left of the key (track, turn, a missing inout) still has to show,
        // or two rows would wear the same label.
        var bits = new List<string>(3);
        if (course.InOut <= 0)
        {
            bits.Add("unspecified");
        }

        if (course.RaceTrackId > 0)
        {
            bits.Add("track " + course.RaceTrackId);
        }

        if (course.Turn != 0)
        {
            bits.Add("turn " + course.Turn);
        }

        return bits.Count == 0 ? "unspecified" : string.Join(", ", bits);
    }

    private static string Format(string name, params string?[] parts)
    {
        var kept = new List<string>(parts.Length);
        foreach (string? part in parts)
        {
            if (!string.IsNullOrEmpty(part))
            {
                kept.Add(part);
            }
        }

        if (kept.Count == 0)
        {
            return name;
        }

        return name + " (" + string.Join(", ", kept) + ")";
    }
}
