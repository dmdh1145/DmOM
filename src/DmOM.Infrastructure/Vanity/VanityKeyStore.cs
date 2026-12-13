using DmOM.Core.Abstractions;
using DmOM.Core.Models;

namespace DmOM.Infrastructure.Vanity;

/// <summary>Scans an output directory for mkp224o key folders and verifies each one.</summary>
public sealed class VanityKeyStore : IVanityKeyStore
{
    private readonly IIdentityVerifier _verifier;

    public VanityKeyStore(IIdentityVerifier verifier)
    {
        _verifier = verifier;
    }

    public IReadOnlyList<VanityKeyInfo> Scan(string outputDirectory)
    {
        if (string.IsNullOrWhiteSpace(outputDirectory) || !Directory.Exists(outputDirectory))
        {
            return Array.Empty<VanityKeyInfo>();
        }

        var results = new List<VanityKeyInfo>();
        foreach (string dir in Directory.EnumerateDirectories(outputDirectory, "*.onion"))
        {
            IdentityInfo info = _verifier.Verify(dir);
            results.Add(new VanityKeyInfo
            {
                Address = info.OnionAddress,
                DirectoryPath = dir,
                IsValid = info.IsValid,
                Problem = info.Problem,
                FingerprintSha256 = info.FingerprintSha256,
                CreatedAt = Directory.GetCreationTimeUtc(dir)
            });
        }

        return results
            .OrderByDescending(k => k.CreatedAt)
            .ThenBy(k => k.Address, StringComparer.Ordinal)
            .ToArray();
    }
}
