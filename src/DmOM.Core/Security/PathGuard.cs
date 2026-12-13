using DmOM.Core.Models;

namespace DmOM.Core.Security;

/// <summary>Path validation that keeps every file DmOM writes inside an expected root.</summary>
public static class PathGuard
{
    public static string RequireExistingDirectory(string? path, string label)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ConfigurationException(DmOM.Core.Localization.L.T("未配置。"));
        }
        string full;
        try
        {
            full = Path.GetFullPath(path);
        }
        catch (Exception ex)
        {
            throw new ConfigurationException(DmOM.Core.Localization.L.T("路径无效"), ex);
        }
        if (!Directory.Exists(full))
        {
            throw new ConfigurationException(DmOM.Core.Localization.L.T("不存在"));
        }
        return full;
    }

    public static string RequireExistingFile(string? path, string label)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ConfigurationException(DmOM.Core.Localization.L.T("未配置。"));
        }
        string full;
        try
        {
            full = Path.GetFullPath(path);
        }
        catch (Exception ex)
        {
            throw new ConfigurationException(DmOM.Core.Localization.L.T("路径无效"), ex);
        }
        if (!File.Exists(full))
        {
            throw new ConfigurationException(DmOM.Core.Localization.L.T("不存在"));
        }
        return full;
    }

    public static string EnsureDirectory(string path, string label)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ConfigurationException(DmOM.Core.Localization.L.T("未配置。"));
        }
        string full = Path.GetFullPath(path);
        Directory.CreateDirectory(full);
        return full;
    }

    /// <summary>True when <paramref name="candidate"/> is inside <paramref name="root"/> (no traversal escape).</summary>
    public static bool IsUnder(string root, string candidate)
    {
        string fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                          + Path.DirectorySeparatorChar;
        string fullCandidate = Path.GetFullPath(candidate);
        return fullCandidate.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Rejects characters that would break file names or torrc quoting.</summary>
    public static string SanitizeSingleName(string name, string label)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ConfigurationException(DmOM.Core.Localization.L.T("为空。"));
        }
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Contains('"') || name.Contains(".."))
        {
            throw new ConfigurationException(DmOM.Core.Localization.L.T("包含非法字符。"));
        }
        return name;
    }
}
