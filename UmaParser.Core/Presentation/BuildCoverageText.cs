using System.Text;

namespace UmaParser.Presentation;

/// <summary>
/// File coverage for a mixed Team Trials drop. The selector shows one line for the
/// selected build. The full list is the tooltip on that line.
/// </summary>
public static class BuildCoverageText
{
    /// <summary><c>Air Groove #1 (Late): 167 of 194 files.</c></summary>
    public static string Selected(string nameWithStyle, int files, int fileCount)
    {
        string word = fileCount == 1 ? "file" : "files";
        return $"{nameWithStyle}: {files} of {fileCount} {word}.";
    }

    /// <summary>Every build, for the tooltip. Empty when there is nothing to list.</summary>
    public static string Detail(IReadOnlyList<(string Name, int Files)> builds, int fileCount)
    {
        if (builds.Count == 0 || fileCount <= 0)
        {
            return "";
        }

        var text = new StringBuilder();
        text.Append(builds.Count);
        text.Append(builds.Count == 1 ? " build across " : " builds across ");
        text.Append(fileCount);
        text.Append(fileCount == 1 ? " file." : " files.");
        foreach ((string name, int files) in builds)
        {
            text.Append(' ');
            text.Append(name);
            text.Append(": ");
            text.Append(files);
            text.Append(" of ");
            text.Append(fileCount);
            text.Append(fileCount == 1 ? " file." : " files.");
        }

        return text.ToString();
    }
}
