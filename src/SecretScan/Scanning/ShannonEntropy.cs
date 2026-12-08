using System.Text;

namespace SecretScan.Scanning;

/// <summary>Gitleaks-compatible Shannon entropy.</summary>
public static class ShannonEntropy
{
    /// <summary>
    /// Reproduces gitleaks <c>shannonEntropy</c>: symbol frequencies are counted per Unicode
    /// scalar (Go rune) but divided by the length of the string in UTF-8 bytes.
    /// </summary>
    public static double Compute(string data)
    {
        if (data.Length == 0)
        {
            return 0;
        }

        var counts = new Dictionary<Rune, int>();
        var order = new List<Rune>();
        foreach (var rune in data.EnumerateRunes())
        {
            if (counts.TryGetValue(rune, out var count))
            {
                counts[rune] = count + 1;
            }
            else
            {
                counts[rune] = 1;
                order.Add(rune);
            }
        }

        var invLength = 1.0 / Encoding.UTF8.GetByteCount(data);
        double entropy = 0;
        foreach (var rune in order)
        {
            var freq = counts[rune] * invLength;
            entropy -= freq * Math.Log2(freq);
        }

        return entropy;
    }
}
