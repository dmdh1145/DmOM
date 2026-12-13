using DmOM.Core.Identity;
using DmOM.Tests.Helpers;
using Xunit;

namespace DmOM.Tests;

public sealed class IdentityVerifierTests
{
    private readonly IdentityVerifier _verifier = new();

    [Fact]
    public void Verify_AcceptsGeneratedIdentity()
    {
        var (dir, _, address) = TestIdentity.Create();
        try
        {
            var info = _verifier.Verify(dir);

            Assert.True(info.IsValid, info.Problem);
            Assert.Equal(address, info.OnionAddress);
            Assert.Equal(56, info.OnionAddress.Length);
            Assert.True(info.HostnameValid);
            Assert.True(info.PublicKeyValid);
            Assert.True(info.SecretKeyValid);
            Assert.True(info.SecretMatchesPublic);
            Assert.True(info.AddressMatchesPublicKey);
            Assert.Equal(64, info.FingerprintSha256.Length);
        }
        finally
        {
            TestIdentity.Delete(dir);
        }
    }

    [Fact]
    public void Verify_RejectsHostnameThatDoesNotMatchPublicKey()
    {
        var (dir, _, _) = TestIdentity.Create();
        try
        {
            File.WriteAllText(Path.Combine(dir, "hostname"),
                "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.onion");
            var info = _verifier.Verify(dir);
            Assert.False(info.IsValid);
            Assert.NotNull(info.Problem);
        }
        finally
        {
            TestIdentity.Delete(dir);
        }
    }

    [Fact]
    public void Verify_RejectsTruncatedSecretKey()
    {
        var (dir, _, _) = TestIdentity.Create();
        try
        {
            string secret = Path.Combine(dir, "hs_ed25519_secret_key");
            byte[] data = File.ReadAllBytes(secret);
            File.WriteAllBytes(secret, data[..64]);
            var info = _verifier.Verify(dir);
            Assert.False(info.IsValid);
            Assert.False(info.SecretKeyValid);
        }
        finally
        {
            TestIdentity.Delete(dir);
        }
    }

    [Fact]
    public void Verify_RejectsSecretKeyWithWrongScalar()
    {
        var (dir, pub, addr) = TestIdentity.Create();
        try
        {
            // Replace scalar with a different one: derivation no longer matches the public key.
            string secret = Path.Combine(dir, "hs_ed25519_secret_key");
            byte[] data = File.ReadAllBytes(secret);
            data[32] ^= 0x01;
            data[0] = data[0];
            File.WriteAllBytes(secret, data);

            var info = _verifier.Verify(dir);
            Assert.False(info.IsValid);
            Assert.False(info.SecretMatchesPublic);
            Assert.NotNull(pub);
            Assert.NotNull(addr);
        }
        finally
        {
            TestIdentity.Delete(dir);
        }
    }

    [Fact]
    public void Verify_ReportsMissingDirectory()
    {
        var info = _verifier.Verify(Path.Combine(Path.GetTempPath(), "dmom-does-not-exist-" + Guid.NewGuid().ToString("N")));
        Assert.False(info.IsValid);
        Assert.Contains("不存在", info.Problem);
    }

    [Fact]
    public void Verify_RealIdentityOnDisk_IfPresent()
    {
        string root = Directory.Exists(@"I:\DmOM-Keys") ? @"I:\DmOM-Keys" : @"D:\DmOM-Keys";
        if (!Directory.Exists(root)) return;
        string? dir = Directory.EnumerateDirectories(root, "*.onion").FirstOrDefault();
        if (dir is null) return;

        var info = _verifier.Verify(dir);
        Assert.True(info.IsValid, info.Problem);
        Assert.StartsWith("dmdh", info.OnionAddress);
        Assert.Equal(56, info.OnionAddress.Length);
    }
}
