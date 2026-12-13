using System.Diagnostics;
using System.Security.Principal;

namespace DmOM.Infrastructure.Security;

/// <summary>
/// Hardens file system ACLs with icacls. DmOM deliberately shells out to the signed
/// Windows utility instead of taking a dependency on the ACL NuGet package.
/// </summary>
public static class AclHelper
{
    public static string CurrentUser => WindowsIdentity.GetCurrent().Name;

    public static void RestrictDirectory(string path)
    {
        Run("icacls", path, "/inheritance:r", "/grant:r",
            $"{CurrentUser}:(OI)(CI)F", @"NT AUTHORITY\SYSTEM:(OI)(CI)F");
    }

    public static void RestrictFile(string path)
    {
        Run("icacls", path, "/inheritance:r", "/grant:r",
            $"{CurrentUser}:F", @"NT AUTHORITY\SYSTEM:F");
    }

    /// <summary>Returns the textual ACL for display; no mutation.</summary>
    public static string Describe(string path) => Run("icacls", path);

    private static string Run(string fileName, params string[] arguments)
    {
        var info = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(info)
            ?? throw new InvalidOperationException(DmOM.Core.Localization.L.T("未能启动。"));
        string stdout = process.StandardOutput.ReadToEnd();
        string stderr = process.StandardError.ReadToEnd();
        if (!process.WaitForExit(15000))
        {
            try { process.Kill(entireProcessTree: true); } catch (Exception) { }
            throw new TimeoutException(DmOM.Core.Localization.L.T("执行超时。"));
        }
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(DmOM.Core.Localization.L.T("失败"));
        }
        return stdout.Trim();
    }
}
