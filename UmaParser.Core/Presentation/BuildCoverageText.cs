namespace UmaParser.Presentation;

/// <summary>
/// File coverage for a mixed Team Trials drop. The selector shows one line for the selected build.
/// </summary>
public static class BuildCoverageText
{
    /// <summary><c>Air Groove #1 (Late): 167 of 194 files.</c></summary>
    public static string Selected(string nameWithStyle, int files, int fileCount)
    {
        string word = fileCount == 1 ? "file" : "files";
        return $"{nameWithStyle}: {files} of {fileCount} {word}.";
    }
}
