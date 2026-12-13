namespace DmOM.Infrastructure;

/// <summary>Locates a locally installed Tor Browser so .onion links can open in it.</summary>
public static class TorBrowserLocator
{
    private static readonly string[] RelativeCandidates =
    {
        @"Tor Browser\Browser\firefox.exe",
        @"Desktop\Tor Browser\Browser\firefox.exe",
        @"Downloads\Tor Browser\Browser\firefox.exe",
        @"Applications\Tor Browser\Browser\firefox.exe"
    };

    public static string? Find()
    {
        var roots = new List<string>
        {
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
        };
        foreach (string drive in new[] { @"C:\", @"D:\", @"E:\", @"I:\" })
        {
            roots.Add(drive);
        }

        foreach (string root in roots.Where(r => !string.IsNullOrWhiteSpace(r)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            foreach (string relative in RelativeCandidates)
            {
                string candidate = Path.Combine(root, relative);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }
        return null;
    }

    public const string DownloadUrl = "https://www.torproject.org/download/";
}
