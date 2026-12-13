using DmOM.Core.Models;

namespace DmOM.Core.Models;

public sealed class VanityProgress
{
    public bool Running { get; init; }
    public int Found { get; init; }
    public int Target { get; init; } = 1;
    public double KeysPerSecond { get; init; }
    public double Attempts { get; init; }
    public double Probability { get; init; }
    public TimeSpan Elapsed { get; init; }
    public string? LastAddress { get; init; }
    public string? LastError { get; init; }
}

public sealed class VanityKeyInfo
{
    public required string Address { get; init; }
    public required string DirectoryPath { get; init; }
    public bool IsValid { get; init; }
    public string? Problem { get; init; }
    public string FingerprintSha256 { get; init; } = string.Empty;
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed record VanityMinerOptions(
    string ExecutablePath,
    string Prefix,
    int Count,
    int Threads,
    string OutputDirectory);
