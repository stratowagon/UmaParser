using UmaParser.Analysis;
using UmaParser.DataModel.RaceScenario;
using UmaParser.DataModel.ResponseData;
using UmaParser.MasterData;
using UmaParser.ObjectModel;
using Xunit;

namespace UmaParser.Core.Tests.Analysis;

public sealed class TrackCourseSplitTests
{
    [Fact]
    public void Same_name_and_distance_stay_two_rows()
    {
        TrackCourse inner = new(101, 10008, "Kyoto", 1600, 1, 1, 2);
        TrackCourse outer = new(102, 10008, "Kyoto", 1600, 1, 1, 3);
        TrackCourse only = new(201, 10001, "Sapporo", 1200, 1, 1, 1);

        TracksReport report = TracksAnalyzer.Analyze(
            new[] { Sample(inner, finish: 1), Sample(outer, finish: 4), Sample(only, finish: 2) },
            "Tester");

        Assert.Equal(3, report.TotalRaces);
        Assert.Equal(3, report.Rows.Count);
        TracksRow innerRow = Assert.Single(report.Rows, row => row.Track == "Kyoto (inner)");
        TracksRow outerRow = Assert.Single(report.Rows, row => row.Track == "Kyoto (outer)");
        Assert.Equal(1600, innerRow.Distance);
        Assert.Equal(1600, outerRow.Distance);
        Assert.Equal(1, innerRow.Races);
        Assert.Equal(1, outerRow.Races);
        Assert.Equal(1, innerRow.AvgPlace);
        Assert.Equal(4, outerRow.AvgPlace);
        Assert.Equal("Sapporo", Assert.Single(report.Rows, row => row.Distance == 1200).Track);
    }

    [Fact]
    public void Turf_and_dirt_are_added_only_when_inout_does_not_separate_the_rows()
    {
        TrackCourse turf = new(1, 10006, "Tokyo", 1600, 1, 2, 1);
        TrackCourse dirt = new(2, 10006, "Tokyo", 1600, 2, 2, 1);
        TracksReport both = TracksAnalyzer.Analyze(new[] { Sample(turf, 1), Sample(dirt, 2) }, "Tester");
        Assert.Equal(new[] { "Tokyo (Dirt)", "Tokyo (Turf)" }, both.Rows.Select(row => row.Track));

        TracksReport one = TracksAnalyzer.Analyze(new[] { Sample(turf, 1) }, "Tester");
        Assert.Equal("Tokyo", Assert.Single(one.Rows).Track);

        TrackCourse hanshinInner = new(3, 10009, "Hanshin", 2000, 1, 1, 2);
        TrackCourse hanshinDirt = new(4, 10009, "Hanshin", 2000, 2, 1, 1);
        TracksReport hanshin = TracksAnalyzer.Analyze(
            new[] { Sample(hanshinInner, 1), Sample(hanshinDirt, 3) },
            "Tester");
        Assert.Equal(new[] { "Hanshin", "Hanshin (inner)" }, hanshin.Rows.Select(row => row.Track));
    }

    [Fact]
    public void Missing_inout_does_not_merge_distinct_course_sets()
    {
        TrackCourse first = new(11, 10008, "Kyoto", 2000, 1, 1, 0);
        TrackCourse second = new(12, 10008, "Kyoto", 2000, 1, 1, 0);
        TracksReport report = TracksAnalyzer.Analyze(new[] { Sample(first, 1), Sample(second, 2) }, "Tester");

        Assert.Equal(2, report.Rows.Count);
        Assert.Equal(1, Assert.Single(report.Rows, row => row.Track == "Kyoto (course 11)").Races);
        Assert.Equal(1, Assert.Single(report.Rows, row => row.Track == "Kyoto (course 12)").Races);

        TrackCourse right = new(0, 0, "Kyoto", 2000, 1, 1, 0);
        TrackCourse left = new(0, 0, "Kyoto", 2000, 1, 2, 0);
        TracksReport byTurn = TracksAnalyzer.Analyze(new[] { Sample(right, 1), Sample(left, 2) }, "Tester");
        Assert.Equal(2, byTurn.Rows.Count);
        Assert.Equal("Kyoto (unspecified, turn 1)", Assert.Single(byTurn.Rows, row => row.Distance == 2000 && row.AvgPlace == 1).Track);
        Assert.Equal("Kyoto (unspecified, turn 2)", Assert.Single(byTurn.Rows, row => row.AvgPlace == 2).Track);
    }

    [Fact]
    public void The_same_course_set_is_one_row()
    {
        TrackCourse again = new(50, 10008, "Kyoto", 1600, 1, 1, 2);
        TracksReport report = TracksAnalyzer.Analyze(new[] { Sample(again, 1), Sample(again, 5) }, "Tester");

        TracksRow row = Assert.Single(report.Rows);
        Assert.Equal("Kyoto", row.Track);
        Assert.Equal(2, row.Races);
        Assert.Equal(1600, row.Distance);
    }

    [Fact]
    public void Team_trials_keep_two_kyoto_layouts_at_the_same_distance()
    {
        IReadOnlyCollection<RaceCourseInfo> courses = GameMasterService.Current.Catalog.GetAllRaceCourses();
        List<RaceCourseInfo> kyoto = courses
            .Where(course => course.Name == "Kyoto" && course.Distance == 1400 && course.Ground == 1)
            .ToList();
        RaceCourseInfo inner = kyoto.First(course => course.InOut == 2);
        RaceCourseInfo innerAgain = kyoto.First(course => course.InOut == 2 && course.InstanceId != inner.InstanceId);
        RaceCourseInfo outer = kyoto.First(course => course.InOut == 3);

        TeamTrialResult trial = Trial(inner.InstanceId, innerAgain.InstanceId, outer.InstanceId);
        TracksReport report = TracksAnalyzer.Analyze(new[] { trial }, trainedCharaId: 7, "Tester");

        Assert.Equal(3, report.TotalRaces);
        Assert.Equal(2, report.Rows.Count);
        Assert.Equal(2, Assert.Single(report.Rows, row => row.Track == "Kyoto (inner)").Races);
        Assert.Equal(1, Assert.Single(report.Rows, row => row.Track == "Kyoto (outer)").Races);
        Assert.All(report.Rows, row => Assert.Equal(1400, row.Distance));
    }

    private static TrackSample Sample(TrackCourse course, int finish)
    {
        var simulation = new RaceScenarioData
        {
            HorseResults =
            {
                new RaceSimulateHorseResultData { FinishOrder = finish - 1, LastSpurtStartDistance = -1 },
            },
        };
        var horse = new RaceHorseData { FrameOrder = 1, TrainedCharaId = 7, TeamId = 1 };
        return new TrackSample(new RaceAppearance(new RaceResult(), simulation, horse), course);
    }

    private static TeamTrialResult Trial(params int[] raceInstanceIds)
    {
        var starts = new List<RaceStartParams>(raceInstanceIds.Length);
        var results = new List<RaceResult>(raceInstanceIds.Length);
        for (int i = 0; i < raceInstanceIds.Length; i++)
        {
            int round = i + 1;
            starts.Add(new RaceStartParams
            {
                Round = round,
                RaceInstanceId = raceInstanceIds[i],
                RaceHorseDataArray =
                {
                    new RaceHorseData
                    {
                        TrainedCharaId = 7,
                        CharaId = 1001,
                        TeamId = 1,
                        TeamMemberId = 1,
                        FrameOrder = 1,
                        RunningStyle = 1,
                    },
                },
            });
            results.Add(new RaceResult
            {
                Round = round,
                DistanceType = 1,
                CharaResultArray =
                {
                    new CharaResult
                    {
                        TrainedCharaId = 7,
                        TeamId = 1,
                        FinishOrder = i + 1,
                    },
                },
            });
        }

        return new TeamTrialResult(new TeamRaceData
        {
            RaceStartParamsArray = starts,
            RaceResultArray = results,
        });
    }
}
