using DmOM.Core.Abstractions;
using DmOM.Core.Models;
using DmOM.Core.Security;

namespace DmOM.Infrastructure.Identity;

/// <summary>
/// Import/export of Tor v3 identities. Copies are additive only: an existing target
/// directory is never overwritten, and the source directory is only read.
/// </summary>
public sealed class FileIdentityStore
{
    private static readonly string[] KeyFiles = { "hostname", "hs_ed25519_public_key", "hs_ed25519_secret_key" };

    private readonly IIdentityVerifier _verifier;

    public FileIdentityStore(IIdentityVerifier verifier)
    {
        _verifier = verifier;
    }

    public IdentityInfo Verify(string directory) => _verifier.Verify(directory);

    /// <summary>Imports a verified identity into <paramref name="destinationRoot"/>&lt;address&gt;.onion.</summary>
    public async Task<IdentityInfo> ImportAsync(string sourceDirectory, string destinationRoot, CancellationToken cancellationToken)
    {
        IdentityInfo source = _verifier.Verify(sourceDirectory);
        if (!source.IsValid)
        {
            throw new IdentityValidationException(source.Problem ?? DmOM.Core.Localization.L.T("源身份无效。"));
        }

        string root = PathGuard.EnsureDirectory(destinationRoot, DmOM.Core.Localization.L.T("身份根目录"));
        string target = Path.Combine(root, source.OnionAddress + ".onion");

        if (Directory.Exists(target))
        {
            throw new IdentityValidationException(DmOM.Core.Localization.L.T("目标身份目录已存在，未覆盖"));
        }
        if (!PathGuard.IsUnder(root, target))
        {
            throw new ConfigurationException(DmOM.Core.Localization.L.T("目标路径越界。"));
        }

        Directory.CreateDirectory(target);
        try
        {
            foreach (string file in KeyFiles)
            {
                string from = Path.Combine(source.DirectoryPath, file);
                string to = Path.Combine(target, file);
                await using (var input = File.OpenRead(from))
                await using (var output = new FileStream(to, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    await input.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
                }
            }

            Security.AclHelper.RestrictDirectory(target);
            IdentityInfo imported = _verifier.Verify(target);
            if (!imported.IsValid)
            {
                throw new IdentityValidationException(DmOM.Core.Localization.L.T("导入后的身份校验失败: ") + (imported.Problem ?? DmOM.Core.Localization.L.T("未知原因")));
            }
            return imported;
        }
        catch
        {
            TryDelete(target);
            throw;
        }
    }

    /// <summary>Copies an identity into a timestamped folder; the source is untouched.</summary>
    public string ExportBackup(string identityDirectory, string backupRoot)
    {
        IdentityInfo identity = _verifier.Verify(identityDirectory);
        if (!identity.IsValid)
        {
            throw new IdentityValidationException(identity.Problem ?? DmOM.Core.Localization.L.T("身份无效，拒绝备份。"));
        }

        string root = PathGuard.EnsureDirectory(backupRoot, DmOM.Core.Localization.L.T("备份目录"));
        string target = Path.Combine(root, $"{identity.OnionAddress}-{DateTime.Now:yyyyMMdd-HHmmss}");
        Directory.CreateDirectory(target);
        foreach (string file in KeyFiles)
        {
            File.Copy(Path.Combine(identityDirectory, file), Path.Combine(target, file), overwrite: false);
        }
        Security.AclHelper.RestrictDirectory(target);
        Security.AclHelper.RestrictFile(Path.Combine(target, "hs_ed25519_secret_key"));
        return target;
    }

    private static void TryDelete(string directory)
    {
        try
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
        catch (Exception)
        {
            // Best effort cleanup of a partially imported directory.
        }
    }
}
