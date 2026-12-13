using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using DmOM.App.Services;
using DmOM.App.Tray;
using DmOM.App.ViewModels;
using DmOM.Core.Abstractions;
using DmOM.Core.Models;

namespace DmOM.App;

public partial class App : Application
{
    private const string MutexName = @"Global\DmOM.SingleInstance";
    private const string ShowMessageName = "DmOM.SHOW_MAIN_WINDOW";

    private static Mutex? _instanceMutex;

    private AppHost? _host;
    private TrayService? _tray;
    private MainWindow? _window;
    private MainViewModel? _viewModel;
    private bool _exiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        bool createdNew;
        _instanceMutex = new Mutex(true, MutexName, out createdNew);
        if (!createdNew)
        {
            uint msg = RegisterWindowMessage(ShowMessageName);
            if (msg != 0)
            {
                PostMessage(new IntPtr(0xffff), msg, IntPtr.Zero, IntPtr.Zero);
            }
            Shutdown();
            return;
        }

        try
        {
            _host = new AppHost();
        }
        catch (Exception ex)
        {
            MessageBox.Show(DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("DmOM 启动失败：")) + ex.Message, "DmOM", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        DispatcherUnhandledException += OnUnhandled;

        DmOM.Core.Localization.Loc.I.SetLanguage(
            string.IsNullOrWhiteSpace(_host.Settings.Language)
                ? DmOM.Core.Localization.Loc.SystemDefault()
                : _host.Settings.Language);
        _viewModel = new MainViewModel(_host, Dispatcher);
        ApplyPalette(_viewModel.Theme, _viewModel.Accent);
        CreateWindow();

        _tray = new TrayService(_viewModel, _window!);
        _tray.ExitRequested += (_, _) => _ = ExitAsync(true);
        _tray.Attach();

        if (_host.Settings.StartMinimized)
        {
            _window?.Hide();
        }

        _host.Logger.Info("app", DmOM.Core.Localization.L.T("DmOM 启动 ·"));
    }

    private void CreateWindow()
    {
        if (_viewModel is null) return;
        var window = new MainWindow(_viewModel);
        window.TrayRequested += (_, _) => HideToTray();
        window.ExitRequested += (_, stopServices) => _ = ExitAsync(stopServices);
        _window = window;
        MainWindow = window;
        window.Show();
    }

    private static void HideToTray() => Current.MainWindow?.Hide();

    internal static (Color Accent, Color AccentText, Color AccentDim) ResolveAccent(string accent, string theme)
    {
        bool light = string.Equals(theme, "light", StringComparison.OrdinalIgnoreCase);
        (string Dark, string Light) pair = accent?.ToLowerInvariant() switch
        {
            "green" => ("#3FB68B", "#1B8060"),
            "purple" => ("#A98BF0", "#6C4FBF"),
            "amber" => ("#D9A441", "#9A6A11"),
            "red" => ("#E06C68", "#B03A36"),
            "cyan" => ("#4FC1C8", "#167F86"),
            _ => ("#5B8DEF", "#2E6BDA")
        };
        Color accentColor = (Color)ColorConverter.ConvertFromString(light ? pair.Light : pair.Dark);
        Color accentText = light ? Colors.White : Color.FromRgb(0x0B, 0x10, 0x20);
        Color accentDim = light
            ? Color.FromArgb(0x33, accentColor.R, accentColor.G, accentColor.B)
            : Color.FromRgb(0x22, 0x30, 0x52);
        return (accentColor, accentText, accentDim);
    }

    public void ApplyPalette(string theme, string accent)
    {
        bool light = string.Equals(theme, "light", StringComparison.OrdinalIgnoreCase);
        var dictionary = new ResourceDictionary
        {
            Source = new Uri($"Themes/{(light ? "Light" : "Dark")}.xaml", UriKind.Relative)
        };

        (Color accentColor, Color accentText, Color accentDim) = ResolveAccent(accent, theme);
        dictionary["Color.Accent"] = accentColor;
        dictionary["Color.AccentText"] = accentText;
        dictionary["Color.AccentDim"] = accentDim;
        dictionary["Brush.Accent"] = new SolidColorBrush(accentColor);
        dictionary["Brush.AccentText"] = new SolidColorBrush(accentText);
        dictionary["Brush.AccentDim"] = new SolidColorBrush(accentDim);

        if (Resources.MergedDictionaries.Count > 0)
        {
            Resources.MergedDictionaries[0] = dictionary;
            if (Resources.MergedDictionaries.Count > 1)
            {
                Resources.MergedDictionaries[1] = new ResourceDictionary
                {
                    Source = new Uri("Styles/Controls.xaml", UriKind.Relative)
                };
            }
        }
        else
        {
            Resources.MergedDictionaries.Add(dictionary);
        }
    }

    /// <summary>Recreates the main window so language-specific XAML text is reloaded.</summary>
    public void ReloadMainWindow()
    {
        if (_window is null) return;
        var old = _window;
        double left = old.Left, top = old.Top, width = old.Width, height = old.Height;
        WindowState state = old.WindowState;
        CreateWindow();
        _tray?.ReplaceWindow(_window!);
        _window!.Left = left;
        _window.Top = top;
        _window.Width = width;
        _window.Height = height;
        _window.WindowState = state;
        old.AllowClose();
        old.Close();
    }

    /// <summary>Swaps the palette in place; all brushes are DynamicResource so live windows refresh.</summary>
    public void ApplyVisualSettings()
    {
        if (_viewModel is null) return;
        ApplyPalette(_viewModel.Theme, _viewModel.Accent);
        if (_window is null) return;
        if (_window.FindName("Root") is FrameworkElement root)
        {
            root.InvalidateVisual();
        }
    }

    private async Task ExitAsync(bool stopServices)
    {
        if (_exiting) return;
        _exiting = true;

        // Never leave a window-less process behind if the dispatcher refuses to end.
        _ = Task.Run(async () =>
        {
            await Task.Delay(2500).ConfigureAwait(false);
            Environment.Exit(0);
        });
        try
        {
            if (_host is not null)
            {
                if (stopServices)
                {
                    await _host.ShutdownAsync();
                }
                _host.Logger.Info("app", DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("退出")));
            }
        }
        catch (Exception ex)
        {
            _host?.Logger.Error("app", DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("退出异常")), ex);
        }
        finally
        {
            if (_window is not null)
            {
                _window.AllowClose();
                _window.Close();
            }
            _tray?.Dispose();
            _tray = null;
            Shutdown();
        }
    }

    private void OnUnhandled(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        _host?.Logger.Error("app", DmOM.Core.Localization.L.T(DmOM.Core.Localization.L.T("未处理异常")), e.Exception);
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }

    internal static uint ShowWindowMessage => RegisterWindowMessage(ShowMessageName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string message);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}
