using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using Bitmap = System.Drawing.Bitmap;
using Color = System.Drawing.Color;
using Font = System.Drawing.Font;
using FontStyle = System.Drawing.FontStyle;
using Graphics = System.Drawing.Graphics;
using Icon = System.Drawing.Icon;
using RectangleF = System.Drawing.RectangleF;
using SolidBrush = System.Drawing.SolidBrush;
using StringAlignment = System.Drawing.StringAlignment;
using StringFormat = System.Drawing.StringFormat;
using DmOM.App.ViewModels;

namespace DmOM.App.Tray;

/// <summary>
/// Tray icon, context menu and window activation.
/// The icon is added exactly once per process and removed on every exit path,
/// otherwise Windows keeps stale entries in the notification-area cache.
/// </summary>
public sealed class TrayService : IDisposable
{
    private readonly MainViewModel _viewModel;
    private readonly NotifyIcon _notifyIcon;
    private readonly Icon _icon;
    private IntPtr _iconHandle;
    private Window? _window;
    private bool _disposed;

    public TrayService(MainViewModel viewModel, Window window)
    {
        _viewModel = viewModel;
        _window = window;
        _icon = BuildIcon(out _iconHandle);
        _notifyIcon = new NotifyIcon
        {
            Icon = _icon,
            Visible = true,
            Text = "DmOM"
        };

        var menu = new ContextMenuStrip { ShowImageMargin = false };
        menu.Items.Add(Item(DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("启动服务")), () => _viewModel.StartCommand.Execute(null)));
        menu.Items.Add(Item(DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("停止服务")), () => _viewModel.StopCommand.Execute(null)));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Item(DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("打开 Onion 地址")), () => _viewModel.OpenOnionCommand.Execute(null)));
        menu.Items.Add(Item(DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("复制 Onion 地址")), () => _viewModel.CopyAddressCommand.Execute(null)));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Item(DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("打开日志目录")), () => _viewModel.OpenLogFolderCommand.Execute(null)));
        menu.Items.Add(Item(DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("显示主窗口")), ShowWindow));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Item(DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("退出 DmOM")), () => ExitRequested?.Invoke(this, EventArgs.Empty)));

        menu.Opening += (_, _) =>
        {
            menu.Items[0].Enabled = _viewModel.IsIdle;
            menu.Items[1].Enabled = _viewModel.IsIdle && _viewModel.IsRunning;
            menu.Items[3].Enabled = !string.IsNullOrEmpty(_viewModel.Address);
            menu.Items[4].Enabled = !string.IsNullOrEmpty(_viewModel.Address);
        };

        _notifyIcon.ContextMenuStrip = menu;
        _notifyIcon.DoubleClick += (_, _) => ShowWindow();
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) ShowWindow();
        };
    }

    public event EventHandler? ExitRequested;

    public Window? CurrentWindow => _window;

    /// <summary>Kept for API symmetry; the icon is already visible from construction.</summary>
    public void Attach()
    {
        if (_disposed) return;
        _notifyIcon.Visible = true;
    }

    public void ReplaceWindow(Window window) => _window = window;

    public void ShowWindow()
    {
        if (_window is null) return;
        _window.Show();
        if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }
        _window.Activate();
        _window.Topmost = true;
        _window.Topmost = false;
        _window.Focus();
    }

    public void ShowNotification(string title, string message)
    {
        if (_disposed) return;
        try
        {
            _notifyIcon.ShowBalloonTip(2500, title, message, ToolTipIcon.Info);
        }
        catch (Exception)
        {
        }
    }

    private static ToolStripMenuItem Item(string text, Action action)
    {
        var item = new ToolStripMenuItem(text);
        item.Click += (_, _) => action();
        return item;
    }

    /// <summary>Draws the DmOM mark at runtime so the build carries no binary icon asset.</summary>
    private static Icon BuildIcon(out IntPtr handle)
    {
        using var bitmap = new Bitmap(64, 64);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            int pad = 4;
            int radius = 12;
            using var path = new GraphicsPath();
            int d = radius * 2;
            var rect = new Rectangle(pad, pad, 64 - pad * 2, 64 - pad * 2);
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            using var background = new SolidBrush(Color.FromArgb(27, 28, 36));
            g.FillPath(background, path);

            using var font = new Font("Segoe UI", 47, FontStyle.Bold, GraphicsUnit.Pixel);
            using var text = new SolidBrush(Color.FromArgb(230, 232, 240));
            var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("D", font, text, new RectangleF(0, 1, 64, 64), format);
        }
        handle = bitmap.GetHicon();
        using var temp = Icon.FromHandle(handle);
        return (Icon)temp.Clone();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try
        {
            _notifyIcon.Visible = false;
        }
        catch (Exception)
        {
        }

        _notifyIcon.Dispose();
        _icon.Dispose();
        if (_iconHandle != IntPtr.Zero)
        {
            DestroyIcon(_iconHandle);
            _iconHandle = IntPtr.Zero;
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr handle);
}
