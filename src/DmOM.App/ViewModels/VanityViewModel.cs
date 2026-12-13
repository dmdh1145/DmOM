using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using DmOM.App.Services;
using DmOM.Core.Abstractions;
using DmOM.Core.Models;
using DmOM.Core.Vanity;
using Microsoft.Win32;

namespace DmOM.App.ViewModels;

public sealed class VanityRow
{
    public required string Address { get; init; }
    public required string DirectoryPath { get; init; }
    public bool IsValid { get; init; }
    public string StatusText => IsValid ? DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("已验证")) : DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("无效"));
    public string Phase => IsValid ? "ok" : "err";
    public string CreatedText { get; init; } = string.Empty;
    public string Fingerprint { get; init; } = string.Empty;
}

public sealed class VanityViewModel : ObservableObject
{
    private readonly AppHost _host;
    private readonly Dispatcher _dispatcher;
    private readonly DispatcherTimer _timer;

    private string _minerPath = string.Empty;
    private string _prefix;
    private int _count;
    private int _threads;
    private string _outputDirectory;
    private bool _isMining;
    private int _probabilityPercent;
    private string _speedText = "—";
    private string _triedText = "—";
    private string _foundText = "0 / 1";
    private string _elapsedText = "—";
    private string _etaText = "—";
    private string _statusText = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("就绪"));
    private VanityRow? _selected;
    private bool _isComplete;
    private readonly DispatcherTimer _smoothTimer;
    private int _smoothFrom;
    private DateTime _smoothStart;

    public VanityViewModel(AppHost host, Dispatcher dispatcher)
    {
        _host = host;
        _dispatcher = dispatcher;

        var s = host.Settings;
        _minerPath = s.MinerExecutablePath;
        _prefix = string.IsNullOrWhiteSpace(s.VanityPrefix) ? "dmdh" : s.VanityPrefix;
        _count = Math.Max(1, s.VanityCount);
        _threads = Math.Clamp(s.VanityThreads, 1, 8);
        _outputDirectory = string.IsNullOrWhiteSpace(s.VanityDirectory)
            ? DmOM.Infrastructure.DmOMEnvironment.DefaultIdentityRoot + @"\vanity"
            : s.VanityDirectory;

        StartCommand = new AsyncRelayCommand(StartAsync, () => !IsMining);
        StopCommand = new AsyncRelayCommand(StopAsync, () => IsMining);
        RescanCommand = new RelayCommand(Scan, () => !IsMining);
        BrowseMinerCommand = new RelayCommand(BrowseMiner, () => !IsMining);
        BrowseOutputCommand = new RelayCommand(BrowseOutput, () => !IsMining);
        CopyCommand = new RelayCommand(Copy, () => Selected is not null);
        OpenCommand = new RelayCommand(OpenFolder, () => Selected is not null);
        UseCommand = new RelayCommand(UseAsIdentity, () => Selected is { IsValid: true } && !IsMining);

        _host.Miner.ProgressChanged += OnProgress;

        Scan();
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();

        _smoothTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
        _smoothTimer.Tick += (_, _) => SmoothTick();
    }

    public AsyncRelayCommand StartCommand { get; }
    public AsyncRelayCommand StopCommand { get; }
    public RelayCommand RescanCommand { get; }
    public RelayCommand BrowseMinerCommand { get; }
    public RelayCommand BrowseOutputCommand { get; }
    public RelayCommand CopyCommand { get; }
    public RelayCommand OpenCommand { get; }
    public RelayCommand UseCommand { get; }

    public ObservableCollection<VanityRow> Keys { get; } = new();

    public string MinerPath { get => _minerPath; set => Set(ref _minerPath, value); }
    public string Prefix { get => _prefix; set => Set(ref _prefix, value); }
    public int Count { get => _count; set => Set(ref _count, value); }
    public int Threads { get => _threads; set => Set(ref _threads, value); }
    public string OutputDirectory { get => _outputDirectory; set => Set(ref _outputDirectory, value); }

    public bool IsMining
    {
        get => _isMining;
        private set
        {
            if (!Set(ref _isMining, value)) return;
            Raise(nameof(IsIdle));
            StartCommand.RaiseCanExecuteChanged();
            StopCommand.RaiseCanExecuteChanged();
            RescanCommand.RaiseCanExecuteChanged();
            BrowseMinerCommand.RaiseCanExecuteChanged();
            BrowseOutputCommand.RaiseCanExecuteChanged();
            UseCommand.RaiseCanExecuteChanged();
        }
    }

    public bool IsIdle => !_isMining;

    public int ProbabilityPercent { get => _probabilityPercent; private set => Set(ref _probabilityPercent, value); }

    public bool IsComplete { get => _isComplete; private set => Set(ref _isComplete, value); }
    public string SpeedText { get => _speedText; private set => Set(ref _speedText, value); }
    public string TriedText { get => _triedText; private set => Set(ref _triedText, value); }
    public string FoundText { get => _foundText; private set => Set(ref _foundText, value); }
    public string ElapsedText { get => _elapsedText; private set => Set(ref _elapsedText, value); }
    public string EtaText { get => _etaText; private set => Set(ref _etaText, value); }
    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }

    public VanityRow? Selected
    {
        get => _selected;
        set
        {
            if (!Set(ref _selected, value)) return;
            CopyCommand.RaiseCanExecuteChanged();
            OpenCommand.RaiseCanExecuteChanged();
            UseCommand.RaiseCanExecuteChanged();
        }
    }

    private async Task StartAsync()
    {
        if (IsMining) return;

        if (!VanityMath.IsValidPrefix(Prefix))
        {
            StatusText = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("前缀只能使用小写 base32 字符（a-z、2-7）"));
            return;
        }
        if (!File.Exists(MinerPath))
        {
            StatusText = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("未找到 mkp224o.exe，请先选择工具路径"));
            return;
        }

        try
        {
            var settings = _host.Settings;
            settings.MinerExecutablePath = MinerPath.Trim();
            settings.VanityDirectory = OutputDirectory.Trim();
            settings.VanityPrefix = Prefix.Trim();
            settings.VanityCount = Math.Max(1, Count);
            settings.VanityThreads = Math.Clamp(Threads, 1, 8);
            _host.Save();

            _host.Miner.Start(new VanityMinerOptions(
                MinerPath.Trim(),
                Prefix.Trim(),
                Math.Max(1, Count),
                Math.Clamp(Threads, 1, 8),
                OutputDirectory.Trim()));

            IsMining = true;
            StatusText = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("挖掘中"));
            _smoothTimer.Stop();
            IsComplete = false;
            ProbabilityPercent = 0;
            FoundText = $"0 / {Math.Max(1, Count)}";
            SpeedText = "—";
            TriedText = "—";
            ElapsedText = "0s";
            EtaText = "—";
        }
        catch (Exception ex)
        {
            StatusText = ex.Message;
            IsMining = false;
        }

        await Task.CompletedTask;
    }

    private async Task StopAsync()
    {
        try
        {
            await _host.Miner.StopAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _host.Logger.Warn("vanity", DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("停止失败: ")) + ex.Message);
        }
        IsMining = false;
        _smoothTimer.Stop();
        IsComplete = false;
        StatusText = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("已停止"));
        Scan();
    }

    private void Tick()
    {
        if (!IsMining) return;

        VanityProgress progress = _host.Miner.GetProgress();
        Apply(progress);

        if (!progress.Running)
        {
            IsMining = false;
            bool done = progress.Found >= progress.Target;
            StatusText = done ? DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("已完成")) : DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("任务结束"));
            if (done) SmoothToFull();
            Scan();
        }
    }

    private void OnProgress(object? sender, VanityProgress progress)
    {
        if (!_dispatcher.CheckAccess())
        {
            _dispatcher.BeginInvoke(() => Apply(progress));
            return;
        }
        Apply(progress);
    }

    /// <summary>Animates the bar from its current value to 100% over ~500ms.</summary>
    private void SmoothToFull()
    {
        if (ProbabilityPercent >= 100)
        {
            ProbabilityPercent = 100;
            IsComplete = true;
            return;
        }

        _smoothFrom = ProbabilityPercent;
        _smoothStart = DateTime.UtcNow;
        _smoothTimer.Start();
    }

    private void SmoothTick()
    {
        double t = Math.Clamp((DateTime.UtcNow - _smoothStart).TotalMilliseconds / 520.0, 0, 1);
        double eased = 1 - Math.Pow(1 - t, 3);
        int value = (int)Math.Round(_smoothFrom + (100 - _smoothFrom) * eased);
        ProbabilityPercent = Math.Clamp(value, _smoothFrom, 100);

        if (t >= 1)
        {
            _smoothTimer.Stop();
            ProbabilityPercent = 100;
            IsComplete = true;
        }
    }

    private void Apply(VanityProgress p)
    {
        ProbabilityPercent = Math.Clamp((int)Math.Round(p.Probability * 100), 0, 100);
        SpeedText = FormatNumber(p.KeysPerSecond) + "/s";
        TriedText = FormatNumber(p.Attempts);
        FoundText = $"{p.Found} / {p.Target}";
        ElapsedText = FormatDuration(p.Elapsed);

        double expected = VanityMath.ExpectedKeys(Math.Max(1, Prefix.Length));
        int need = Math.Max(1, p.Target - p.Found);
        if (p.KeysPerSecond > 0.1)
        {
            EtaText = FormatDuration(TimeSpan.FromSeconds(need * expected / p.KeysPerSecond));
        }
    }

    private void Scan()
    {
        try
        {
            var rows = _host.VanityStore.Scan(OutputDirectory)
                .Select(k => new VanityRow
                {
                    Address = k.Address,
                    DirectoryPath = k.DirectoryPath,
                    IsValid = k.IsValid,
                    Fingerprint = k.FingerprintSha256,
                    CreatedText = k.CreatedAt.ToLocalTime().ToString("MM-dd HH:mm")
                })
                .ToList();

            string? keep = Selected?.DirectoryPath;
            Keys.Clear();
            foreach (VanityRow row in rows) Keys.Add(row);
            Selected = Keys.FirstOrDefault(k => k.DirectoryPath == keep) ?? Keys.FirstOrDefault();
        }
        catch (Exception ex)
        {
            StatusText = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("扫描失败: ")) + ex.Message;
        }
    }

    private void BrowseMiner()
    {
        var dialog = new OpenFileDialog { Title = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("选择 mkp224o.exe")), Filter = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("mkp224o|mkp224o.exe|可执行文件|*.exe")) };
        if (dialog.ShowDialog() == true) MinerPath = dialog.FileName;
    }

    private void BrowseOutput()
    {
        var dialog = new OpenFolderDialog { Title = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("选择输出目录")) };
        if (dialog.ShowDialog() == true) OutputDirectory = dialog.FolderName;
    }

    private void Copy()
    {
        if (Selected is null) return;
        try
        {
            Clipboard.SetText(Selected.Address + ".onion");
        }
        catch (Exception ex)
        {
            StatusText = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("复制失败: ")) + ex.Message;
        }
    }

    private void OpenFolder()
    {
        if (Selected is null) return;
        try
        {
            Process.Start(new ProcessStartInfo { FileName = Selected.DirectoryPath, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusText = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("打开失败: ")) + ex.Message;
        }
    }

    private void UseAsIdentity()
    {
        if (Selected is null || !Selected.IsValid) return;
        var result = MessageBox.Show(
            "将下列地址设为当前 Onion 身份？\n\n" + Selected.Address + ".onion\n\n服务需要重新启动后生效。",
            "DmOM",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes) return;

        if (OnIdentitySelected is not null)
        {
            OnIdentitySelected(Selected.DirectoryPath);
            StatusText = DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("已设为当前身份"));
        }
    }

    public Action<string>? OnIdentitySelected { get; set; }

    private static string FormatNumber(double n)
    {
        if (double.IsNaN(n) || double.IsInfinity(n) || n <= 0) return "—";
        if (n >= 1e9) return (n / 1e9).ToString("N2") + "B";
        if (n >= 1e6) return (n / 1e6).ToString("N2") + "M";
        if (n >= 1e3) return (n / 1e3).ToString("N1") + "K";
        return n.ToString("N0");
    }

    private static string FormatDuration(TimeSpan t)
    {
        if (t <= TimeSpan.Zero) return "—";
        if (t.TotalHours >= 1) return $"{(int)t.TotalHours}h {t.Minutes}m";
        if (t.TotalMinutes >= 1) return $"{t.Minutes}m {t.Seconds}s";
        return $"{t.Seconds}s";
    }
}
