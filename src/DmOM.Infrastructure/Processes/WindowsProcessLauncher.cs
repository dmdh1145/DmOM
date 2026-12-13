using System.Diagnostics;
using System.Text;
using DmOM.Core.Abstractions;
using DmOM.Core.Models;

namespace DmOM.Infrastructure.Processes;

/// <summary>Child process wrapper that keeps a bounded tail of stdout/stderr.</summary>
public sealed class ManagedProcess : IProcessHandle
{
    private const int TailLimit = 16 * 1024;
    private readonly Process _process;
    private readonly StringBuilder _stdout = new();
    private readonly StringBuilder _stderr = new();
    private readonly object _gate = new();

    public ManagedProcess(Process process, string executablePath)
    {
        _process = process;
        ExecutablePath = executablePath;
        Id = process.Id;
        StartedAt = DateTimeOffset.Now;
        _process.OutputDataReceived += (_, e) => Append(_stdout, e.Data);
        _process.ErrorDataReceived += (_, e) => Append(_stderr, e.Data);
    }

    public int Id { get; }
    public DateTimeOffset StartedAt { get; }
    public string ExecutablePath { get; }

    public bool HasExited
    {
        get
        {
            try
            {
                return _process.HasExited;
            }
            catch (InvalidOperationException)
            {
                return true;
            }
        }
    }

    public int? ExitCode
    {
        get
        {
            try
            {
                return HasExited ? _process.ExitCode : null;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    public string StandardOutputTail
    {
        get { lock (_gate) return _stdout.ToString(); }
    }

    public string StandardErrorTail
    {
        get { lock (_gate) return _stderr.ToString(); }
    }

    public async Task WaitForExitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(timeout);
        await _process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
    }

    public async Task TerminateAsync(CancellationToken cancellationToken)
    {
        if (HasExited) return;

        try
        {
            _process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // Already gone
        }
        catch (Exception ex)
        {
            throw new ProcessStartException(DmOM.Core.Localization.L.T("终止进程 失败"), ex);
        }

        try
        {
            await _process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Caller timed out; the kill request is already issued.
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (!HasExited)
            {
                _process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception)
        {
            // Best effort on dispose.
        }

        await Task.Yield();
        _process.Dispose();
    }

    private void Append(StringBuilder builder, string? line)
    {
        if (line is null) return;
        lock (_gate)
        {
            builder.AppendLine(line);
            if (builder.Length > TailLimit)
            {
                builder.Remove(0, builder.Length - TailLimit);
            }
        }
    }
}

/// <summary>Starts child processes and remembers them so shutdown only touches DmOM's own children.</summary>
public sealed class WindowsProcessLauncher : IProcessLauncher
{
    private readonly List<IProcessHandle> _owned = new();
    private readonly object _gate = new();

    public IReadOnlyList<IProcessHandle> Owned
    {
        get { lock (_gate) return _owned.ToArray(); }
    }

    public IProcessHandle Start(ProcessSpec spec, Action<string>? onStdout = null, Action<string>? onStderr = null)
    {
        ArgumentNullException.ThrowIfNull(spec);

        if (!File.Exists(spec.ExecutablePath))
        {
            throw new ProcessStartException(DmOM.Core.Localization.L.T("可执行文件不存在"));
        }

        var info = new ProcessStartInfo
        {
            FileName = spec.ExecutablePath,
            WorkingDirectory = spec.WorkingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = false
        };
        foreach (string argument in spec.Arguments)
        {
            info.ArgumentList.Add(argument);
        }
        if (spec.Environment is not null)
        {
            foreach (var pair in spec.Environment)
            {
                info.Environment[pair.Key] = pair.Value;
            }
        }

        Process process;
        try
        {
            process = Process.Start(info) ?? throw new ProcessStartException(DmOM.Core.Localization.L.T("进程未能创建。"));
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new ProcessStartException(DmOM.Core.Localization.L.T("启动 失败"), ex);
        }

        var managed = new ManagedProcess(process, spec.ExecutablePath);
        process.OutputDataReceived += (_, e) => onStdout?.Invoke(e.Data ?? string.Empty);
        process.ErrorDataReceived += (_, e) => onStderr?.Invoke(e.Data ?? string.Empty);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        lock (_gate)
        {
            _owned.Add(managed);
        }
        return managed;
    }

    public bool TryGetOwned(int processId, out IProcessHandle? handle)
    {
        lock (_gate)
        {
            handle = _owned.FirstOrDefault(p => p.Id == processId);
            return handle is not null;
        }
    }
}
