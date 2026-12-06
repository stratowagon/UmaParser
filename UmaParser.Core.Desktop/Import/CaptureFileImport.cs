namespace UmaParser.Import;

/// <summary>
/// Path-based capture import for a desktop shell. Reads the file bytes, then calls
/// <see cref="CaptureImportService.TryImport(string, byte[])"/>. A browser host passes
/// those bytes itself and does not use this type.
/// </summary>
public static class CaptureFileImport
{
    public static CaptureImportResult TryImportPath(string filePath)
    {
        string fileName = Path.GetFileName(filePath);
        string extension = Path.GetExtension(filePath);
        DateTime lastWriteUtc = File.GetLastWriteTimeUtc(filePath);

        try
        {
            CaptureImportResult result = extension.ToLowerInvariant() switch
            {
                ".json" => CaptureImportService.TryImport(fileName, File.ReadAllBytes(filePath)),
                _ => UnsupportedExtension(fileName, extension),
            };

            return result.WithFileTimestamp(lastWriteUtc);
        }
        catch (Exception ex)
        {
            return Failed(fileName, ImportStatus.InvalidFormat, ex.Message).WithFileTimestamp(lastWriteUtc);
        }
    }

    private static CaptureImportResult UnsupportedExtension(string fileName, string extension) =>
        Failed(fileName, ImportStatus.UnsupportedExtension, $"Unsupported file extension: {extension}");

    private static CaptureImportResult Failed(string fileName, ImportStatus status, string? message) =>
        new()
        {
            FileName = fileName,
            Status = status,
            ErrorMessage = message,
        };
}
