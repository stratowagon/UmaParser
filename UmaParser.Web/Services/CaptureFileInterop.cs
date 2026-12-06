using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;

namespace UmaParser.Web;

/// <summary>
/// Bulk file read. The browser reads each file with <c>arrayBuffer()</c> and returns one byte buffer per batch.
/// </summary>
[SupportedOSPlatform("browser")]
internal static partial class CaptureFileInterop
{
    private static bool _ready;

    internal static async Task EnsureAsync(string moduleUrl)
    {
        if (_ready)
        {
            return;
        }

        await JSHost.ImportAsync("umaparserCaptureFiles", moduleUrl);
        _ready = true;
    }

    [JSImport("beginDrop", "umaparserCaptureFiles")]
    internal static partial int BeginDrop(int maxFiles);

    [JSImport("prepareSlice", "umaparserCaptureFiles")]
    internal static partial Task<int> PrepareSlice(int start, int count, double maxBytes);

    [JSImport("copySlice", "umaparserCaptureFiles")]
    internal static partial void CopySlice([JSMarshalAs<JSType.MemoryView>] Span<byte> destination);
}
