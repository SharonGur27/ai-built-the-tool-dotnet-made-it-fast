using System.Text;
using SecretScan.Scanning;

namespace SecretScan.Tests;

/// <summary>E3: the pooled reader must produce exactly what File.ReadAllBytes + Decode produced.</summary>
public class PooledReaderTests
{
    public static IEnumerable<object[]> Contents()
    {
        yield return [Array.Empty<byte>()];
        yield return [Encoding.UTF8.GetBytes("abc")];
        yield return [new byte[] { 0xEF, 0xBB, 0xBF, (byte)'a', (byte)'b' }];
        yield return [new byte[] { 0xEF, 0xBB, 0xBF }];
        yield return [new byte[] { 0xFF, (byte)'a', 0xC3 }]; // invalid UTF-8, truncated sequence at end
        yield return [new byte[] { (byte)'x', 0, (byte)'y' }]; // binary
        yield return [Encoding.UTF8.GetBytes(new string('x', FileContentReader.BinarySniffLength) + "\0tail")]; // NUL after sniff window
        yield return [Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("line \u00e9\u212A\U0001F600 ghp_\r\n", 20_000)))]; // > LOH threshold, multi-byte
    }

    [Theory]
    [MemberData(nameof(Contents))]
    public void ReadPooledMatchesRead(byte[] content)
    {
        using var dir = new ScratchDir();
        var path = dir.WriteBytes("f.bin", content);

        var expectedStatus = FileContentReader.Read(path, out var expectedText, out var expectedLength);
        var status = FileContentReader.ReadPooled(path, out var chars, out var count, out var length);
        try
        {
            Assert.Equal(expectedStatus, status);
            Assert.Equal(expectedLength, length);
            if (status == ReadStatus.Text)
            {
                Assert.Equal(expectedText, new string(chars!, 0, count));
            }
            else
            {
                Assert.Null(chars);
            }
        }
        finally
        {
            if (chars is not null)
            {
                System.Buffers.ArrayPool<char>.Shared.Return(chars);
            }
        }
    }

    [Fact]
    public void ReadPooledMissingFileThrowsLikeRead()
    {
        using var dir = new ScratchDir();
        var path = Path.Combine(dir.Path, "missing.txt");
        var expected = Assert.ThrowsAny<IOException>(() => FileContentReader.Read(path, out _, out _));
        var actual = Assert.ThrowsAny<IOException>(() => FileContentReader.ReadPooled(path, out _, out _, out _));
        Assert.Equal(expected.GetType(), actual.GetType());
        Assert.Equal(expected.Message, actual.Message);
    }

    [Fact]
    public void SpanDetectionOnLargerBufferIgnoresTrailingGarbage()
    {
        // Pooled buffers are longer than the text; only the slice must be scanned.
        var text = "a = \"" + TestSecrets.For("github-pat").Value + "\"\n";
        var buffer = (text + "\n" + TestSecrets.For("gitlab-pat").Value + " gitleaks:allow").ToCharArray();
        var fromSpan = Detector.Detect(buffer.AsSpan(0, text.Length), Rules.RuleSet.All);
        var fromString = Detector.Detect(text, Rules.RuleSet.All);
        Assert.Equal(fromString, fromSpan);
        Assert.Single(fromSpan);
    }
}
