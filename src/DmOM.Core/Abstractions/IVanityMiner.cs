using DmOM.Core.Models;

namespace DmOM.Core.Abstractions;

/// <summary>Owner of exactly one vanity-mining child process.</summary>
public interface IVanityMiner
{
    bool IsRunning { get; }
    event EventHandler<VanityProgress>? ProgressChanged;
    void Start(VanityMinerOptions options);
    Task StopAsync(CancellationToken cancellationToken);
    VanityProgress GetProgress();
}

/// <summary>Reads generated key directories and verifies them.</summary>
public interface IVanityKeyStore
{
    IReadOnlyList<VanityKeyInfo> Scan(string outputDirectory);
}
