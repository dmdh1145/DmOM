using System.Security.Cryptography;
using System.Text;
using DmOM.Core.Crypto;

namespace DmOM.Core.Onion;

/// <summary>Tor v3 address arithmetic: onion = base32(pubkey || checksum || version).</summary>
public static class OnionAddress
{
    public const int AddressLength = 56;
    public const string Suffix = ".onion";
    private static readonly byte[] ChecksumPrefix = Encoding.ASCII.GetBytes(".onion checksum");

    /// <summary>checksum = sha3_256(".onion checksum" || pubkey || 0x03)[0..2]</summary>
    public static byte[] ComputeChecksum(ReadOnlySpan<byte> publicKey)
    {
        if (publicKey.Length != 32) throw new ArgumentException(DmOM.Core.Localization.L.T("公钥必须为 32 字节"), nameof(publicKey));
        var buffer = new byte[ChecksumPrefix.Length + 32 + 1];
        ChecksumPrefix.CopyTo(buffer, 0);
        publicKey.CopyTo(buffer.AsSpan(ChecksumPrefix.Length));
        buffer[^1] = 0x03;
        byte[] digest = Sha3.Hash256(buffer);
        return digest[..2];
    }

    public static string Compute(ReadOnlySpan<byte> publicKey)
    {
        if (publicKey.Length != 32) throw new ArgumentException(DmOM.Core.Localization.L.T("公钥必须为 32 字节"), nameof(publicKey));
        var raw = new byte[32 + 2 + 1];
        publicKey.CopyTo(raw);
        byte[] checksum = ComputeChecksum(publicKey);
        raw[32] = checksum[0];
        raw[33] = checksum[1];
        raw[34] = 0x03;
        return Base32Lower.Encode(raw);
    }

    /// <summary>Full structural validation: length, alphabet, version byte and checksum.</summary>
    public static bool IsValidV3(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return false;
        string value = address.Trim();
        if (value.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase))
        {
            value = value[..^Suffix.Length];
        }
        if (value.Length != AddressLength) return false;
        if (!Base32Lower.IsBase32(value)) return false;

        byte[] raw;
        try
        {
            raw = Base32Lower.Decode(value);
        }
        catch (FormatException)
        {
            return false;
        }
        if (raw.Length != 35) return false;
        if (raw[34] != 0x03) return false;

        byte[] expected = ComputeChecksum(raw.AsSpan(0, 32));
        return raw[32] == expected[0] && raw[33] == expected[1];
    }

    public static bool HasPrefix(string? address, string prefix)
    {
        if (string.IsNullOrWhiteSpace(address) || string.IsNullOrEmpty(prefix)) return false;
        return address.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    public static string Normalize(string address)
    {
        string value = (address ?? string.Empty).Trim().ToLowerInvariant();
        return value.EndsWith(Suffix) ? value[..^Suffix.Length] : value;
    }
}
