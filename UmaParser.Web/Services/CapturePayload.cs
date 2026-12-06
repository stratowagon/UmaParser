using System.Buffers.Binary;
using System.Text;

namespace UmaParser.Web;

/// <summary>
/// Decodes the byte buffer produced by <c>wwwroot/js/captureFiles.js</c>.
/// </summary>
internal static class CapturePayload
{
    internal static List<IncomingCapture> Decode(ReadOnlySpan<byte> payload)
    {
        var captures = new List<IncomingCapture>();
        if (payload.Length < 4)
        {
            return captures;
        }

        int offset = 0;
        int count = (int)BinaryPrimitives.ReadUInt32LittleEndian(payload.Slice(offset));
        offset += 4;
        for (int i = 0; i < count; i++)
        {
            string name = ReadString(payload, ref offset);
            long size = (long)BinaryPrimitives.ReadDoubleLittleEndian(payload.Slice(offset));
            offset += 8;
            long modifiedMs = (long)BinaryPrimitives.ReadDoubleLittleEndian(payload.Slice(offset));
            offset += 8;
            string error = ReadString(payload, ref offset);
            int textLength = (int)BinaryPrimitives.ReadUInt32LittleEndian(payload.Slice(offset));
            offset += 4;
            byte[]? json = textLength == 0
                ? null
                : payload.Slice(offset, textLength).ToArray();
            offset += textLength;
            var modified = modifiedMs > 0
                ? DateTimeOffset.FromUnixTimeMilliseconds(modifiedMs)
                : DateTimeOffset.UnixEpoch;
            captures.Add(new IncomingCapture(
                name,
                json,
                size,
                modified,
                string.IsNullOrEmpty(error) ? null : error));
        }

        return captures;
    }

    private static string ReadString(ReadOnlySpan<byte> payload, ref int offset)
    {
        int length = (int)BinaryPrimitives.ReadUInt32LittleEndian(payload.Slice(offset));
        offset += 4;
        string text = length == 0 ? "" : Encoding.UTF8.GetString(payload.Slice(offset, length));
        offset += length;
        return text;
    }
}
