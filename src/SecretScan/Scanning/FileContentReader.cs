using System.Buffers;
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

    /// <summary>
    /// Reads and decodes a file into a char buffer rented from <see cref="ArrayPool{T}.Shared"/>, with the
    /// same result as <see cref="Read"/> (same open flags as File.ReadAllBytes, same binary sniff, same
    /// decoder) but without allocating a byte[] and a string per file. On <see cref="ReadStatus.Text"/> the
    /// caller owns <paramref name="chars"/> (first <paramref name="charCount"/> are the text) and must return
    /// it to ArrayPool&lt;char&gt;.Shared. I/O errors propagate to the caller.
    /// </summary>
    public static ReadStatus ReadPooled(string path, out char[]? chars, out int charCount, out long length)
    {
        chars = null;
        charCount = 0;
        byte[]? bytes = null;
        try
        {
            int count;
            byte[]? unpooled = null;
            using (var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.Read, FileOptions.SequentialScan))
            {
                long fileLength;
                try
                {
                    fileLength = RandomAccess.GetLength(handle);
                }
                catch (NotSupportedException)
                {
                    fileLength = -1; // non-seekable handle: use File.ReadAllBytes below
                }

                if (fileLength > Array.MaxLength)
                {
                    throw new IOException("The file is too long. This operation is currently limited to supporting files less than 2 gigabytes in size.");
                }

                if (fileLength < 0)
                {
                    count = -1;
                }
                else if (fileLength > 0)
                {
                    // Known length: read exactly that many bytes, like File.ReadAllBytes.
                    bytes = ArrayPool<byte>.Shared.Rent((int)fileLength);
                    count = 0;
                    while (count < fileLength)
                    {
                        var n = RandomAccess.Read(handle, bytes.AsSpan(count, (int)fileLength - count), count);
                        if (n == 0)
                        {
                            throw new EndOfStreamException();
                        }

                        count += n;
                    }
                }
                else
                {
                    // Length 0 may still have content (like File.ReadAllBytes): read until end of file.
                    bytes = ArrayPool<byte>.Shared.Rent(4096);
                    count = 0;
                    while (true)
                    {
                        if (count == bytes.Length)
                        {
                            var bigger = ArrayPool<byte>.Shared.Rent(checked(bytes.Length * 2));
                            bytes.AsSpan(0, count).CopyTo(bigger);
                            ArrayPool<byte>.Shared.Return(bytes);
                            bytes = bigger;
                        }

                        var n = RandomAccess.Read(handle, bytes.AsSpan(count), count);
                        if (n == 0)
                        {
                            break;
                        }

                        count += n;
                    }
                }
            }

            if (count < 0)
            {
                unpooled = File.ReadAllBytes(path);
                count = unpooled.Length;
            }

            length = count;
            ReadOnlySpan<byte> content = (unpooled ?? bytes).AsSpan(0, count);
            if (IsBinary(content))
            {
                return ReadStatus.Binary;
            }

            ReadOnlySpan<byte> bom = [0xEF, 0xBB, 0xBF];
            if (content.StartsWith(bom))
            {
                content = content[bom.Length..];
            }

            chars = ArrayPool<char>.Shared.Rent(Math.Max(1, Utf8.GetMaxCharCount(content.Length)));
            charCount = Utf8.GetChars(content, chars);
            return ReadStatus.Text;
        }
        finally
        {
            if (bytes is not null)
            {
                ArrayPool<byte>.Shared.Return(bytes);
            }
        }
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
