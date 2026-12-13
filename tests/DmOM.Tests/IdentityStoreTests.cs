using DmOM.Core.Identity;
using DmOM.Core.Models;
using DmOM.Infrastructure.Identity;
using DmOM.Tests.Helpers;
using Xunit;

namespace DmOM.Tests;

public sealed class IdentityStoreTests
{
    [Fact]
    public async Task Import_CopiesVerifiedIdentity_WithoutTouchingSource()
    {
        var (source, _, address) = TestIdentity.Create();
        string root = Path.Combine(Path.GetTempPath(), "dmom-import-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new FileIdentityStore(new IdentityVerifier());
            IdentityInfo imported = await store.ImportAsync(source, root, CancellationToken.None);

            Assert.True(imported.IsValid, imported.Problem);
            Assert.Equal(address, imported.OnionAddress);
            Assert.True(Directory.Exists(Path.Combine(root, address + ".onion")));
            Assert.True(File.Exists(Path.Combine(root, address + ".onion", "hs_ed25519_secret_key")));

            // Source untouched
            Assert.True(File.Exists(Path.Combine(source, "hostname")));
            Assert.Equal(3, Directory.GetFiles(source).Length);
        }
        finally
        {
            TestIdentity.Delete(source);
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task Import_RefusesToOverwriteExistingIdentity()
    {
        var (source, _, _) = TestIdentity.Create();
        string root = Path.Combine(Path.GetTempPath(), "dmom-import-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new FileIdentityStore(new IdentityVerifier());
            await store.ImportAsync(source, root, CancellationToken.None);

            await Assert.ThrowsAsync<IdentityValidationException>(
                () => store.ImportAsync(source, root, CancellationToken.None));
        }
        finally
        {
            TestIdentity.Delete(source);
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public void ExportBackup_WritesAllThreeFiles()
    {
        var (source, _, address) = TestIdentity.Create();
        string backupRoot = Path.Combine(Path.GetTempPath(), "dmom-backup-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new FileIdentityStore(new IdentityVerifier());
            string target = store.ExportBackup(source, backupRoot);

            Assert.StartsWith(address, Path.GetFileName(target));
            Assert.Equal(3, Directory.GetFiles(target).Length);
            Assert.True(File.Exists(Path.Combine(target, "hostname")));
            Assert.True(File.Exists(Path.Combine(target, "hs_ed25519_public_key")));
            Assert.True(File.Exists(Path.Combine(target, "hs_ed25519_secret_key")));
        }
        finally
        {
            TestIdentity.Delete(source);
            if (Directory.Exists(backupRoot)) Directory.Delete(backupRoot, true);
        }
    }
}
