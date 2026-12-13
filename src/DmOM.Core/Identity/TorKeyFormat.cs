using DmOM.Core.Crypto;

namespace DmOM.Core.Identity;

/// <summary>
/// Tor v3 key file layout constants and strict validation helpers.
///
/// hs_ed25519_public_key : 64 bytes = 32-byte header + 32-byte public key
/// hs_ed25519_secret_key : 96 bytes = 32-byte header + 32-byte scalar a + 32-byte nonce prefix
///
/// The public key is NOT stored inside the secret key file; it is derived as A = a*B.
/// </summary>
public static class TorKeyFormat
{
    public const int PublicKeyFileSize = 64;
    public const int SecretKeyFileSize = 96;
    public const int HeaderSize = 32;

    public static ReadOnlySpan<byte> PublicKeyHeader => "== ed25519v1-public: type0 =="u8;
    public static ReadOnlySpan<byte> SecretKeyHeader => "== ed25519v1-secret: type0 =="u8;

    /// <summary>Header bytes padded with 0x00 up to 32 bytes.</summary>
    public static byte[] PaddedHeader(ReadOnlySpan<byte> header)
    {
        var buffer = new byte[HeaderSize];
        header.CopyTo(buffer);
        return buffer;
    }

    public static bool HasHeader(ReadOnlySpan<byte> file, ReadOnlySpan<byte> header)
    {
        if (file.Length < HeaderSize) return false;
        if (!file[..header.Length].SequenceEqual(header)) return false;
        for (int i = header.Length; i < HeaderSize; i++)
        {
            if (file[i] != 0) return false;
        }
        return true;
    }

    public static byte[] ReadPublicKey(ReadOnlySpan<byte> file)
    {
        if (file.Length != PublicKeyFileSize) throw new ArgumentException(DmOM.Core.Localization.L.T("公钥文件长度错误"));
        if (!HasHeader(file, PublicKeyHeader)) throw new ArgumentException(DmOM.Core.Localization.L.T("公钥文件头错误"));
        return file[HeaderSize..PublicKeyFileSize].ToArray();
    }

    public static byte[] ReadSecretScalar(ReadOnlySpan<byte> file)
    {
        if (file.Length != SecretKeyFileSize) throw new ArgumentException(DmOM.Core.Localization.L.T("私钥文件长度错误"));
        if (!HasHeader(file, SecretKeyHeader)) throw new ArgumentException(DmOM.Core.Localization.L.T("私钥文件头错误"));
        return file[HeaderSize..(HeaderSize + 32)].ToArray();
    }

    public static byte[] PublicKeyFromSecretFile(ReadOnlySpan<byte> file) =>
        Ed25519.ScalarMultiplyBase(ReadSecretScalar(file));
}
