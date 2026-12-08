namespace UmaParser.MasterData;

/// <summary>
/// One <c>race_instance</c> resolved through <c>race.course_set</c> to a <c>race_course_set</c> row.
/// Many instances share one course set. Tracks rows are keyed by that course, not by name + distance.
/// </summary>
/// <remarks>
/// <para><c>Ground</c>: 1 turf, 2 dirt.</para>
/// <para><c>Turn</c>: 1 right, 2 left, 4 straight.</para>
/// <para><c>InOut</c>: 1 neither, 2 inner, 3 outer, 4 outer-inner. 0 means the field was not loaded.</para>
/// <para>
/// <c>CourseSetId</c> is <c>race_course_set.id</c> and <c>RaceTrackId</c> is <c>race_course_set.race_track_id</c>.
/// Both are 0 in the checked-in embedded fallback until <c>Tools/ExportFallback</c> is re-run against a
/// <c>master.mdb</c>. Tracks still separates layouts by ground, turn, and inout, and does not fold a
/// missing inout back into name + distance.
/// </para>
/// </remarks>
public sealed record RaceCourseInfo(
    int InstanceId,
    string Name,
    int Distance,
    int Ground,
    int Turn,
    int InOut,
    int CourseSetId = 0,
    int RaceTrackId = 0);
