using UmaParser.MasterData;
using Xunit;

namespace UmaParser.Core.Tests.MasterData;

public sealed class OutfitNicknameSyncTests
{
    [Fact]
    public void Merge_keeps_custom_nicknames_rewrites_placeholders_and_adds_missing_alts()
    {
        const string existing =
            """
            namespace UmaParser.MasterData;
            internal static class OutfitNicknames
            {
                internal static readonly Dictionary<int, string> ByCardId = new()
                {
                    [100103] = "Alt 9", // stale
                    [100102] = "summer", // old comment
                    [100199] = "custom", // keep
                    [100101] = "original", // dropped
                };
            }
            """;

        OutfitNicknameCard[] cards =
        [
            new(100101, "Special Week", "[Special Dreamer] Special Week", "[Special Dreamer]"),
            new(100104, "Special Week", "", ""),
            new(100102, "Special Week", "[Hopp'n♪Happy Heart] Special Week", "[Hopp'n♪Happy Heart]"),
            new(100103, "Special Week", "[Ruler of Japan] Special Week", "[Ruler of Japan]"),
        ];

        OutfitNicknameSyncResult result = OutfitNicknameSync.Merge(existing, cards);

        Assert.Contains(
            "[100102] = \"summer\", // Special Week · 02 · [Hopp'n♪Happy Heart] Special Week · [Hopp'n♪Happy Heart]",
            result.Source);
        Assert.Contains(
            "[100103] = \"Alt 3\", // Special Week · 03 · [Ruler of Japan] Special Week · [Ruler of Japan]",
            result.Source);
        Assert.Contains("[100104] = \"Alt 4\", // Special Week · 04", result.Source);
        Assert.Contains("[100199] = \"custom\", // keep", result.Source);
        Assert.DoesNotContain("100101", result.Source);
        Assert.DoesNotContain("original", result.Source);
        Assert.DoesNotContain("Alt 9", result.Source);
        Assert.DoesNotContain("old comment", result.Source);

        int summer = result.Source.IndexOf("[100102]", StringComparison.Ordinal);
        int alt3 = result.Source.IndexOf("[100103]", StringComparison.Ordinal);
        int alt4 = result.Source.IndexOf("[100104]", StringComparison.Ordinal);
        int custom = result.Source.IndexOf("[100199]", StringComparison.Ordinal);
        Assert.True(summer < alt3 && alt3 < alt4 && alt4 < custom);

        Assert.Equal(2, result.CustomKept);
        Assert.Equal(2, result.Placeholders);
        Assert.Equal(1, result.Added);

        OutfitNicknameSyncResult again = OutfitNicknameSync.Merge(result.Source, cards);
        Assert.Equal(result.Source, again.Source);
        Assert.Equal(0, again.Added);
    }

    [Fact]
    public void Merge_refuses_a_line_it_cannot_parse()
    {
        InvalidDataException ex = Assert.Throws<InvalidDataException>(() =>
            OutfitNicknameSync.Merge("[100102] = summer,\n", []));
        Assert.Contains("100102", ex.Message);
    }

    [Fact]
    public void UpdateFile_writes_the_merged_source()
    {
        string path = Path.Combine(Path.GetTempPath(), "umaparser-outfit-nicknames-" + Guid.NewGuid().ToString("N") + ".cs");
        try
        {
            File.WriteAllText(path, "[100102] = \"keep\", // old\n");
            OutfitNicknameSyncResult result = OutfitNicknameSync.UpdateFile(
                path,
                [new OutfitNicknameCard(100102, "Special Week", "Card", "Title"), new OutfitNicknameCard(100203, "Silence Suzuka", "", "")]);
            string written = File.ReadAllText(path);
            Assert.Equal(result.Source, written);
            Assert.Contains("[100102] = \"keep\", // Special Week · 02 · Card · Title", written);
            Assert.Contains("[100203] = \"Alt 3\", // Silence Suzuka · 03", written);
            Assert.Equal(1, result.Added);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Checked_in_nicknames_keep_the_sixteen_tags_and_skip_originals()
    {
        Assert.Equal(
            new Dictionary<int, string>
            {
                [100102] = "summer",
                [100103] = "commander",
                [100402] = "stage",
                [100602] = "holiday",
                [101303] = "summer",
                [101502] = "waltz",
                [101602] = "wolf",
                [101702] = "autumn",
                [101802] = "moonlight",
                [102302] = "santa",
                [103002] = "halloween",
                [103102] = "cafe",
                [103402] = "dance",
                [104502] = "mummy",
                [104602] = "idol",
                [106102] = "sakura",
            },
            OutfitNicknames.ByCardId);
        Assert.All(OutfitNicknames.ByCardId.Keys, id => Assert.NotEqual(1, id % 100));
    }
}
