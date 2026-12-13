namespace DmOM.Core.Models;

/// <summary>Result of verifying an on-disk Tor v3 identity.</summary>
public sealed class IdentityInfo
{
    public required string DirectoryPath { get; init; }
    public required string OnionAddress { get; init; }
    public required string PublicKeyHex { get; init; }
    public required string FingerprintSha256 { get; init; }

    public bool HostnameValid { get; init; }
    public bool PublicKeyValid { get; init; }
    public bool SecretKeyValid { get; init; }
    public bool SecretMatchesPublic { get; init; }
    public bool AddressMatchesPublicKey { get; init; }

    public string? Problem { get; init; }

    public bool IsValid => HostnameValid && PublicKeyValid && SecretKeyValid
                           && SecretMatchesPublic && AddressMatchesPublicKey
                           && string.IsNullOrEmpty(Problem);
}
