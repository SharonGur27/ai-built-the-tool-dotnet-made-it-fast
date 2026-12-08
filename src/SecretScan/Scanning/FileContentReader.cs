using System.Text;

namespace SecretScan.Scanning;

public enum ReadStatus
{
    Text,
    Binary,
}

public static class FileContentReader
{
    /// <summary>A file is binary if its first 8000 bytes contain a NUL byte.</summary>
    public const int BinarySniffLength = 8000;

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);

    public static bool IsBinary(ReadOnlySpan<byte> bytes) =>
        bytes[..Math.Min(bytes.Length, BinarySniffLength)].Contains((byte)0);

    /// <summary>Decodes UTF-8 (invalid bytes become U+FFFD) and strips a leading BOM.</summary>
    public static string Decode(ReadOnlySpan<byte> bytes)
    {
        ReadOnlySpan<byte> bom = [0xEF, 0xBB, 0xBF];
        if (bytes.StartsWith(bom))
        {
            bytes = bytes[bom.Length..];
        }

        return Utf8.GetString(bytes);
    }

    /// <summary>Reads a file. I/O errors propagate to the caller.</summary>
    public static ReadStatus Read(string path, out string text, out long length)
    {
        var bytes = File.ReadAllBytes(path);
        length = bytes.LongLength;
        if (IsBinary(bytes))
        {
            text = string.Empty;
            return ReadStatus.Binary;
        }

        text = Decode(bytes);
        return ReadStatus.Text;
    }
}
