using DmOM.Core.Abstractions;
using DmOM.Core.Identity;
using DmOM.Core.Models;
using DmOM.Core.Onion;

namespace DmOM.Core.Identity;

/// <summary>
/// Verifies an on-disk v3 identity with independent cryptographic checks.
/// No key byte ever leaves this class; only hex of the public key and its sha256 are surfaced.
/// </summary>
public sealed class IdentityVerifier : IIdentityVerifier
{
    public IdentityInfo Verify(string identityDirectory)
    {
        if (string.IsNullOrWhiteSpace(identityDirectory))
        {
            return Fail(identityDirectory ?? string.Empty, DmOM.Core.Localization.L.T("身份目录未配置。"));
        }

        string directory;
        try
        {
            directory = Path.GetFullPath(identityDirectory);
        }
        catch (Exception ex)
        {
            return Fail(identityDirectory, DmOM.Core.Localization.L.T("身份目录路径无效"));
        }

        if (!Directory.Exists(directory))
        {
            return Fail(directory, DmOM.Core.Localization.L.T("身份目录不存在。"));
        }

        string hostnamePath = Path.Combine(directory, "hostname");
        string publicPath = Path.Combine(directory, "hs_ed25519_public_key");
        string secretPath = Path.Combine(directory, "hs_ed25519_secret_key");

        foreach (string path in new[] { hostnamePath, publicPath, secretPath })
        {
            if (!File.Exists(path))
            {
                return Fail(directory, DmOM.Core.Localization.L.T("缺少文件"));
            }
        }

        // ---- hostname ----
        string hostname = File.ReadAllText(hostnamePath).Trim();
        bool hostnameValid = hostname.EndsWith(OnionAddress.Suffix, StringComparison.OrdinalIgnoreCase)
                             && OnionAddress.IsValidV3(hostname);
        string address = OnionAddress.Normalize(hostname);

        // ---- public key ----
        byte[] publicFile = File.ReadAllBytes(publicPath);
        bool publicKeyValid = publicFile.Length == TorKeyFormat.PublicKeyFileSize
                              && TorKeyFormat.HasHeader(publicFile, TorKeyFormat.PublicKeyHeader);
        byte[] publicKey = publicKeyValid
            ? publicFile[TorKeyFormat.HeaderSize..TorKeyFormat.PublicKeyFileSize]
            : Array.Empty<byte>();

        // ---- secret key ----
        byte[] secretFile = File.ReadAllBytes(secretPath);
        bool secretKeyValid = secretFile.Length == TorKeyFormat.SecretKeyFileSize
                              && TorKeyFormat.HasHeader(secretFile, TorKeyFormat.SecretKeyHeader);
        bool secretMatchesPublic = false;
        if (secretKeyValid)
        {
            byte[] scalar = secretFile[TorKeyFormat.HeaderSize..(TorKeyFormat.HeaderSize + 32)];
            byte[] derived = Crypto.Ed25519.ScalarMultiplyBase(scalar);
            secretMatchesPublic = publicKey.Length == 32 && derived.AsSpan().SequenceEqual(publicKey);
            Array.Clear(scalar);
            Array.Clear(derived);
        }
        Array.Clear(secretFile);

        bool addressMatchesPublicKey = publicKey.Length == 32
                                       && OnionAddress.Compute(publicKey) == address;

        string publicKeyHex = publicKey.Length == 32 ? Convert.ToHexString(publicKey).ToLowerInvariant() : string.Empty;
        string fingerprint = publicKey.Length == 32
            ? Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(publicKey)).ToLowerInvariant()
            : string.Empty;

        string? problem = null;
        if (!hostnameValid) problem = DmOM.Core.Localization.L.T("hostname 不是合法的 v3 onion 地址。");
        else if (!publicKeyValid) problem = DmOM.Core.Localization.L.T("hs_ed25519_public_key 格式错误。");
        else if (!secretKeyValid) problem = DmOM.Core.Localization.L.T("hs_ed25519_secret_key 格式错误。");
        else if (!secretMatchesPublic) problem = DmOM.Core.Localization.L.T("私钥推导出的公钥与公钥文件不一致。");
        else if (!addressMatchesPublicKey) problem = DmOM.Core.Localization.L.T("hostname 与公钥不匹配。");

        return new IdentityInfo
        {
            DirectoryPath = directory,
            OnionAddress = address,
            PublicKeyHex = publicKeyHex,
            FingerprintSha256 = fingerprint,
            HostnameValid = hostnameValid,
            PublicKeyValid = publicKeyValid,
            SecretKeyValid = secretKeyValid,
            SecretMatchesPublic = secretMatchesPublic,
            AddressMatchesPublicKey = addressMatchesPublicKey,
            Problem = problem
        };
    }

    private static IdentityInfo Fail(string directory, string problem) => new()
    {
        DirectoryPath = directory,
        OnionAddress = string.Empty,
        PublicKeyHex = string.Empty,
        FingerprintSha256 = string.Empty,
        Problem = problem
    };
}
