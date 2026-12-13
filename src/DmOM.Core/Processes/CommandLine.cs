namespace DmOM.Core.Processes;

/// <summary>Splits a Windows-style command line into arguments (double quotes only).</summary>
public static class CommandLine
{
    public static IReadOnlyList<string> Split(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine)) return Array.Empty<string>();

        var result = new List<string>();
        var current = new System.Text.StringBuilder();
        bool inQuotes = false;
        bool hasToken = false;

        foreach (char c in commandLine)
        {
            if (c == '"')
            {
                inQuotes = !inQuotes;
                hasToken = true;
                continue;
            }
            if (char.IsWhiteSpace(c) && !inQuotes)
            {
                if (hasToken)
                {
                    result.Add(current.ToString());
                    current.Clear();
                    hasToken = false;
                }
                continue;
            }
            current.Append(c);
            hasToken = true;
        }

        if (hasToken) result.Add(current.ToString());
        return result;
    }
}
