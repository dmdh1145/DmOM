using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Media;
using DmOM.App.ViewModels;

namespace DmOM.App;

public partial class MainWindow : Window
{
    private bool _allowClose;
    private HwndSource? _source;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        ViewModel = viewModel;
    }

    public MainViewModel ViewModel { get; }

    public event EventHandler? TrayRequested;

    /// <summary>True = stop services before exit.</summary>
    public event EventHandler<bool>? ExitRequested;

    public void AllowClose() => _allowClose = true;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _source = (HwndSource?)PresentationSource.FromVisual(this);
        _source?.AddHook(WndProc);
        UpdateMaximizeGlyph();
    }

    private const int WmGetMinMaxInfo = 0x0024;

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmGetMinMaxInfo)
        {
            ApplyWorkAreaMaxSize(hwnd, lParam);
            handled = true;
        }
        if ((uint)msg == App.ShowWindowMessage)
        {
            Dispatcher.BeginInvoke(() =>
            {
                Show();
                if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
                Activate();
                Topmost = true;
                Topmost = false;
            });
            handled = true;
        }
        return IntPtr.Zero;
    }

    /// <summary>With WindowChrome the default maximize overshoots the work area; clamp it.</summary>
    private static void ApplyWorkAreaMaxSize(IntPtr hwnd, IntPtr lParam)
    {
        IntPtr monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        if (monitor == IntPtr.Zero) return;

        var info = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info)) return;

        var mmi = Marshal.PtrToStructure<MinMaxInfo>(lParam);
        mmi.ptMaxPosition.X = info.rcWork.Left - info.rcMonitor.Left;
        mmi.ptMaxPosition.Y = info.rcWork.Top - info.rcMonitor.Top;
        mmi.ptMaxSize.X = info.rcWork.Right - info.rcWork.Left;
        mmi.ptMaxSize.Y = info.rcWork.Bottom - info.rcWork.Top;
        Marshal.StructureToPtr(mmi, lParam, true);
    }
    private void UpdateMaximizeGlyph()
    {
        if (MaximizeIcon is not null)
        {
            MaximizeIcon.Data = Geometry.Parse(WindowState == WindowState.Maximized
                ? "M2.5,0.5 L9.5,0.5 L9.5,7.5 M0.5,2.5 L7.5,2.5 L7.5,9.5 Z"
                : "M0.5,0.5 L9.5,0.5 L9.5,9.5 L0.5,9.5 Z");
        }
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeClick(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        UpdateMaximizeGlyph();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnStateChanged(object? sender, EventArgs e) => UpdateMaximizeGlyph();

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_allowClose) return;

        // First close: ask once with the themed dialog, then remember the answer.
        if (!ViewModel.CloseBehaviorAsked)
        {
            Choice choice = ViewModel.AskCloseBehaviorOnce();
            if (choice == Choice.MinimizeToTray)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            if (choice == Choice.Cancel)
            {
                e.Cancel = true;
                return;
            }
            e.Cancel = true;
            Dispatcher.BeginInvoke(new Action(() => ExitRequested?.Invoke(this, true)));
            return;
        }

        if (ViewModel.CloseToTray)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        e.Cancel = true;
        Dispatcher.BeginInvoke(new Action(() => ExitRequested?.Invoke(this, true)));
    }

    private const uint MonitorDefaultToNearest = 2;

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo lpmi);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo
    {
        public NativePoint ptReserved;
        public NativePoint ptMaxSize;
        public NativePoint ptMaxPosition;
        public NativePoint ptMinTrackSize;
        public NativePoint ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int cbSize;
        public NativeRect rcMonitor;
        public NativeRect rcWork;
        public uint dwFlags;
    }


    private const double NavRowHeight = 40;

    private void OnWindowLoaded(object sender, RoutedEventArgs e) => SetNavIndicator(NavList.SelectedIndex, animate: false);

    private void OnNavSelectionChanged(object sender, SelectionChangedEventArgs e) => SetNavIndicator(NavList.SelectedIndex, animate: true);

    /// <summary>Slides the 3px accent bar to the active row with a non-linear ease.</summary>
    private void SetNavIndicator(int index, bool animate)
    {
        if (index < 0 || NavIndicator is null) return;

        double target = 9 + index * NavRowHeight;
        if (NavIndicator.RenderTransform is not TranslateTransform transform)
        {
            transform = new TranslateTransform(target, 0);
            NavIndicator.RenderTransform = transform;
        }

        if (!animate)
        {
            transform.BeginAnimation(TranslateTransform.YProperty, null);
            transform.Y = target;
            return;
        }

        var animation = new DoubleAnimation(transform.Y, target, TimeSpan.FromMilliseconds(380))
        {
            EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut }
        };
        transform.BeginAnimation(TranslateTransform.YProperty, animation);
    }
    /// <summary>Subtle fade + slide when switching pages from the left navigation.</summary>
    private void OnTabSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ContentTabs is null) return;

        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (VisualTreeHelper.GetChildrenCount(ContentTabs) == 0) return;
            if (VisualTreeHelper.GetChild(ContentTabs, 0) is not ContentPresenter presenter) return;

            // Fade only: no horizontal movement on page switch.
            presenter.RenderTransform = Transform.Identity;
            presenter.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200))
            {
                EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut }
            });
        }), System.Windows.Threading.DispatcherPriority.Render);
    }
}