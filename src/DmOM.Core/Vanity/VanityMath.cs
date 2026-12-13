using DmOM.Core.Crypto;

namespace DmOM.Core.Vanity;

/// <summary>Pure helpers for vanity prefix validation and progress estimation.</summary>
public static class VanityMath
{
    public const int AlphabetSize = 32;

    public static bool IsValidPrefix(string? prefix)
    {
        if (string.IsNullOrWhiteSpace(prefix)) return false;
        foreach (char c in prefix)
        {
            if (c != char.ToLowerInvariant(c)) return false;
            if (!Base32Lower.IsBase32(c.ToString())) return false;
        }
        return true;
    }

    /// <summary>Probability that at least one match appeared after N candidates.</summary>
    public static double Probability(double attempts, int prefixLength)
    {
        if (attempts <= 0 || prefixLength <= 0) return 0;
        double space = Math.Pow(AlphabetSize, prefixLength);
        return 1 - Math.Exp(-attempts / space);
    }

    public static double ExpectedKeys(int prefixLength) => Math.Pow(AlphabetSize, prefixLength);
}
