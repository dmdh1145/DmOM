using System.Globalization;
using System.Text.RegularExpressions;
using DmOM.Core.Abstractions;
using DmOM.Core.Models;
using DmOM.Core.Vanity;

namespace DmOM.Infrastructure.Vanity;

/// <summary>Runs mkp224o as a child process, parsing its stats and found addresses.</summary>
public sealed class MkP224oMiner : IVanityMiner
{
    private static readonly Regex SpeedRegex = new(@"calc/sec:([0-9.]+)", RegexOptions.CultureInvariant);

    private readonly IProcessLauncher _launcher;
    private readonly ILogSink _log;
    private readonly object _gate = new();

    private IProcessHandle? _process;
    private DateTimeOffset _startedAt;
    private double _speed;
    private int _found;
    private string? _lastAddress;
    private string? _lastError;
    private int _target = 1;
    private string _prefix = string.Empty;

    public MkP224oMiner(IProcessLauncher launcher, ILogSink log)
    {
        _launcher = launcher;
        _log = log;
    }

    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _process is { HasExited: false };
            }
        }
    }

    public event EventHandler<VanityProgress>? ProgressChanged;

    public void Start(VanityMinerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!VanityMath.IsValidPrefix(options.Prefix))
        {
            throw new ConfigurationException(DmOM.Core.Localization.L.T("前缀只能使用小写 base32 字符（a-z、2-7）。"));
        }
        if (IsRunning)
        {
            throw new ConfigurationException(DmOM.Core.Localization.L.T("已有挖掘任务在运行。"));
        }

        Directory.CreateDirectory(options.OutputDirectory);
        _startedAt = DateTimeOffset.Now;
        lock (_gate)
        {
            _speed = 0;
            _found = 0;
            _lastAddress = null;
            _lastError = null;
            _target = Math.Max(1, options.Count);
            _prefix = options.Prefix;
        }

        var spec = new ProcessSpec(
            options.ExecutablePath,
            new[]
            {
                "-d", options.OutputDirectory,
                "-n", options.Count.ToString(CultureInfo.InvariantCulture),
                "-t", Math.Max(1, options.Threads).ToString(CultureInfo.InvariantCulture),
                "-S", "1",
                options.Prefix
            },
            options.OutputDirectory);

        _log.Info("vanity", DmOM.Core.Localization.L.T("开始挖掘 prefix= count= threads="));
        _process = _launcher.Start(spec, OnStdOut, OnStdErr);
        Raise();
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        IProcessHandle? process;
        lock (_gate)
        {
            process = _process;
        }
        if (process is null) return;

        if (!process.HasExited)
        {
            _log.Info("vanity", DmOM.Core.Localization.L.T("停止挖掘任务。"));
            await process.TerminateAsync(cancellationToken).ConfigureAwait(false);
        }
        await process.DisposeAsync().ConfigureAwait(false);
        lock (_gate)
        {
            if (ReferenceEquals(_process, process)) _process = null;
        }
        Raise();
    }

    public VanityProgress GetProgress()
    {
        lock (_gate)
        {
            double elapsed = (DateTimeOffset.Now - _startedAt).TotalSeconds;
            if (_startedAt == default) elapsed = 0;
            double attempts = _speed * elapsed;
            return new VanityProgress
            {
                Running = _process is { HasExited: false },
                Found = _found,
                Target = _target,
                KeysPerSecond = _speed,
                Attempts = attempts,
                Probability = VanityMath.Probability(attempts, _prefix.Length),
                Elapsed = TimeSpan.FromSeconds(elapsed),
                LastAddress = _lastAddress,
                LastError = _lastError
            };
        }
    }

    private void OnStdOut(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return;
        if (line.EndsWith(".onion", StringComparison.OrdinalIgnoreCase))
        {
            string address = line.Trim();
            lock (_gate)
            {
                _found++;
                _lastAddress = address;
            }
            _log.Info("vanity", DmOM.Core.Localization.L.T("命中 ") + address);
            Raise();
        }
    }

    private void OnStdErr(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return;
        Match match = SpeedRegex.Match(line);
        if (!match.Success) return;

        if (!double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double speed))
        {
            return;
        }
        lock (_gate)
        {
            _speed = speed;
        }
        Raise();
    }

    private void Raise()
    {
        try
        {
            ProgressChanged?.Invoke(this, GetProgress());
        }
        catch (Exception ex)
        {
            _log.Warn("vanity", DmOM.Core.Localization.L.T("进度回调异常: ") + ex.Message);
        }
    }
}
