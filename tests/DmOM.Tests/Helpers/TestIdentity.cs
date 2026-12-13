using System.Security.Cryptography;
using System.Text;
using DmOM.Core.Crypto;
using DmOM.Core.Identity;
using DmOM.Core.Onion;

namespace DmOM.Tests.Helpers;

/// <summary>Builds throwaway v3 identities in temp folders so tests never touch real keys.</summary>
public static class TestIdentity
{
    public static string NewDirectory() =>
        Path.Combine(Path.GetTempPath(), "dmom-test-" + Guid.NewGuid().ToString("N"));

    /// <summary>Creates a syntactically and cryptographically valid Tor v3 key set.</summary>
    public static (string Directory, byte[] PublicKey, string Address) Create(string? root = null)
    {
        string dir = Path.Combine(root ?? NewDirectory(), "identity.onion");
        Directory.CreateDirectory(dir);

        byte[] seed = RandomNumberGenerator.GetBytes(32);
        byte[] hash = SHA512.HashData(seed);
        byte[] scalar = hash[..32];
        scalar[0] &= 248;
        scalar[31] &= 127;
        scalar[31] |= 64;
        byte[] publicKey = Ed25519.ScalarMultiplyBase(scalar);
        string address = OnionAddress.Compute(publicKey);

        WriteFiles(dir, address, publicKey, scalar);
        return (dir, publicKey, address);
    }

    public static void WriteFiles(string dir, string address, byte[] publicKey, byte[] scalar)
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "hostname"), address + ".onion" + Environment.NewLine);

        byte[] publicFile = new byte[TorKeyFormat.PublicKeyFileSize];
        TorKeyFormat.PaddedHeader(TorKeyFormat.PublicKeyHeader).CopyTo(publicFile, 0);
        publicKey.CopyTo(publicFile, TorKeyFormat.HeaderSize);
        File.WriteAllBytes(Path.Combine(dir, "hs_ed25519_public_key"), publicFile);

        byte[] secretFile = new byte[TorKeyFormat.SecretKeyFileSize];
        TorKeyFormat.PaddedHeader(TorKeyFormat.SecretKeyHeader).CopyTo(secretFile, 0);
        scalar.CopyTo(secretFile, TorKeyFormat.HeaderSize);
        RandomNumberGenerator.Fill(secretFile.AsSpan(TorKeyFormat.HeaderSize + 32, 32));
        File.WriteAllBytes(Path.Combine(dir, "hs_ed25519_secret_key"), secretFile);
    }

    public static void Delete(string? dir)
    {
        try
        {
            if (dir is not null && Directory.Exists(dir)) Directory.Delete(dir, true);
        }
        catch (IOException)
        {
            // Temp cleanup is best effort.
        }
    }

    public static string Ascii(string value) => Encoding.ASCII.GetString(Encoding.ASCII.GetBytes(value));
}
