using System.Text;

namespace UmaParser.Presentation;

/// <summary>The line under the Skills and Tracks selectors when the Team Trials files are not one roster.</summary>
public static class BuildCoverageText
{
    public static string Summary(IReadOnlyList<(string Name, int Files)> builds, int fileCount)
    {
        if (builds.Count == 0 || fileCount <= 0)
        {
            return "No umas found in the loaded Team Trials files.";
        }

        var text = new StringBuilder();
        text.Append(builds.Count);
        text.Append(builds.Count == 1 ? " build across " : " builds across ");
        text.Append(fileCount);
        text.Append(fileCount == 1 ? " file. " : " files. ");
        foreach ((string name, int files) in builds)
        {
            text.Append(name);
            text.Append(": ");
            text.Append(files);
            text.Append(" of ");
            text.Append(fileCount);
            text.Append(fileCount == 1 ? " file. " : " files. ");
        }

        return text.ToString().TrimEnd();
    }
}
