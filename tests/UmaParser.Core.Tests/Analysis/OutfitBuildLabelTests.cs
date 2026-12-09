using UmaParser.Analysis;
using UmaParser.Core.Tests.TestSupport;
using UmaParser.Import;
using UmaParser.MasterData;
using UmaParser.ObjectModel;
using UmaParser.Presentation;
using Xunit;

namespace UmaParser.Core.Tests.Analysis;

public sealed class OutfitBuildLabelTests
{
    [Fact]
    public void Tags_and_the_card_suffix_fallback_build_the_outfit_label()
    {
        Assert.Equal("Special Week", OutfitName.Format(1001, 100101));
        Assert.Equal("Special Week (summer)", OutfitName.Format(1001, 100102));
        Assert.Equal("Special Week (commander)", OutfitName.Format(1001, 100103));
        Assert.Equal("Special Week (99)", OutfitName.Format(1001, 100199));
        Assert.Equal("[Hopp'n♪Happy Heart]", GameMasterService.Current.Catalog.Format(MasterTextCategory.OutfitTitle, 100102));
    }

    [Fact]
    public void Build_numbers_follow_trained_id_and_a_single_build_has_none()
    {
        UmaIdentity older = Identity(10, 100102);
        UmaIdentity newer = Identity(20, 100102);
        IReadOnlyList<string> labels = OutfitName.LabelAll([newer, older]);
        Assert.Equal("Special Week (summer) #2", labels[0]);
        Assert.Equal("Special Week (summer) #1", labels[1]);
        Assert.Equal("Special Week (summer)", OutfitName.LabelAll([older]).Single());
        Assert.Equal("Special Week (summer) (15000)", OutfitName.FormatIdentity(older with { RankScore = 15000 }, 0));
    }

    [Fact]
    public void Grade_letters_follow_the_best_guess_table_and_unknown_values_stay_numeric()
    {
        Assert.Equal("A+", FinalGradeNames.Format(14));
        Assert.Equal("SS", FinalGradeNames.Format(17));
        Assert.Equal("UG", FinalGradeNames.Format(19));
        Assert.Equal("UG3", FinalGradeNames.Format(22));
        Assert.Equal("UG5", FinalGradeNames.Format(24));
        Assert.Equal("Grade 0", FinalGradeNames.Format(0));
        Assert.Equal("Grade 99", FinalGradeNames.Format(99));
    }

    [Fact]
    public void A_mismatch_lists_both_builds_of_one_card_and_keeps_chart_order()
    {
        TeamTrialBatch batch = TrialSets.Build("TT-Mismatch");
        List<TeamTrialResult> trials = batch.Trials.Values.ToList();
        UmaBuildIndex index = UmaBuildIndex.FromTrials(trials);
        Assert.True(index.TryGet(1017, out UmaBuildInfo? older));
        Assert.True(index.TryGet(1792, out UmaBuildInfo? newer));
        Assert.Equal("Air Groove #1", older.Label);
        Assert.Equal("Air Groove #2", newer.Label);
        Assert.Equal(1, older.BuildNumber);
        Assert.Equal(2, newer.BuildNumber);
        Assert.Equal(3, older.FileCount);
        Assert.Equal(1, newer.FileCount);
        Assert.Contains("A+", older.Tooltip());
        Assert.Contains("SS", newer.Tooltip());
        Assert.Contains("1200/935/1191/703/691", newer.Tooltip());
        Assert.Contains("id 1792", newer.Tooltip());

        SkillsScreen skills = SkillsScreen.Load(batch, new());
        Assert.Contains(skills.Umas, uma => uma.TrainedCharaId == 1017 && uma.Name == "Sprint: Air Groove #1 (Late)");
        Assert.Contains(skills.Umas, uma => uma.TrainedCharaId == 1792 && uma.Name == "Sprint: Air Groove #2 (Late)");
        Assert.DoesNotContain("builds across", skills.Summary);
        Assert.Contains(" of 4 files.", skills.Summary);
        Assert.DoesNotContain("Sprint:", skills.Summary);
        Assert.Contains("builds across", skills.SummaryToolTip);
        Assert.Contains("Sprint: Air Groove #1 (Late): 3 of 4 files.", skills.SummaryToolTip);
        Assert.Contains("Sprint: Air Groove #2 (Late): 1 of 4 files.", skills.SummaryToolTip);

        TracksScreen tracks = TracksScreen.Load(batch, new());
        Assert.Equal(skills.Umas.Select(uma => uma.TrainedCharaId), tracks.Umas.Select(uma => uma.TrainedCharaId));
        Assert.Equal(skills.Summary, tracks.Summary);
        Assert.Equal(skills.SummaryToolTip, tracks.SummaryToolTip);

        PerformanceChart chart = PerformanceChartEngine.Build(trials);
        List<int> ids = chart.Rows.Select(row => row.TrainedCharaId).ToList();
        Assert.Contains(1017, ids);
        Assert.Contains(1792, ids);
        PerformanceUmaRow first = chart.Rows.Single(row => row.TrainedCharaId == 1017);
        PerformanceUmaRow second = chart.Rows.Single(row => row.TrainedCharaId == 1792);
        Assert.Equal("Air Groove #1", first.ShortName);
        Assert.Equal("Air Groove #1", first.Name);
        Assert.Equal("Air Groove #2", second.Name);
        Assert.Equal(1, first.BuildNumber);
        Assert.Equal(2, second.BuildNumber);
        Assert.Contains("1200/935/1191/703/691", second.Tooltip);
        Assert.Equal(ids, PerformanceChartEngine.Build(trials).Rows.Select(row => row.TrainedCharaId));
    }

    [Fact]
    public void A_uniform_roster_does_not_number_a_card_that_appears_once()
    {
        TeamTrialBatch batch = TrialSets.Build("TT-K0");
        PerformanceChart chart = PerformanceChartEngine.Build(batch);
        Assert.Contains(chart.Rows, row => row.Name == "Special Week (summer)");
        Assert.DoesNotContain(chart.Rows, row => row.Name.Contains('#'));
        Assert.All(chart.Rows.Where(row => row.Name == "Special Week (summer)"), row => Assert.Equal(0, row.BuildNumber));

        SkillsScreen skills = SkillsScreen.Load(batch, new());
        Assert.Contains(skills.Umas, uma => uma.Name == "Special Week (summer)");
        Assert.DoesNotContain(skills.Umas, uma => uma.Name.Contains('#'));
    }

    private static UmaIdentity Identity(int trainedCharaId, int cardId) =>
        new(0, "Player", trainedCharaId, cardId / 100, cardId, 0, IsLocalPlayer: true);
}
