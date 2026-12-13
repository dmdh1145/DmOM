using System.Text;

namespace DmOM.Core.Crypto;

/// <summary>RFC 4648 base32, lowercase, unpadded - the alphabet used by v3 onion addresses.</summary>
public static class Base32Lower
{
    private const string Alphabet = "abcdefghijklmnopqrstuvwxyz234567";

    public static string Encode(ReadOnlySpan<byte> data)
    {
        var sb = new StringBuilder((data.Length * 8 + 4) / 5);
        int buffer = 0;
        int bitsLeft = 0;
        foreach (byte b in data)
        {
            buffer = (buffer << 8) | b;
            bitsLeft += 8;
            while (bitsLeft >= 5)
            {
                bitsLeft -= 5;
                sb.Append(Alphabet[(buffer >> bitsLeft) & 0x1f]);
            }
        }
        if (bitsLeft > 0)
        {
            sb.Append(Alphabet[(buffer << (5 - bitsLeft)) & 0x1f]);
        }
        return sb.ToString();
    }

    public static byte[] Decode(string text)
    {
        int buffer = 0;
        int bitsLeft = 0;
        var bytes = new List<byte>(text.Length * 5 / 8 + 1);
        foreach (char c in text)
        {
            int value = Alphabet.IndexOf(char.ToLowerInvariant(c));
            if (value < 0)
            {
                throw new FormatException(DmOM.Core.Localization.L.T("非 base32 字符: ''"));
            }
            buffer = (buffer << 5) | value;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                bitsLeft -= 8;
                bytes.Add((byte)((buffer >> bitsLeft) & 0xff));
            }
        }
        return bytes.ToArray();
    }

    public static bool IsBase32(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        foreach (char c in text)
        {
            if (Alphabet.IndexOf(char.ToLowerInvariant(c)) < 0) return false;
        }
        return true;
    }
}
