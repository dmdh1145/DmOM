using System.Windows;
using System.Windows.Input;
using DmOM.App.ViewModels;

namespace DmOM.App.Views;

public partial class CloseDialog : Window
{
    public CloseDialog()
    {
        InitializeComponent();
    }

    public Choice Result { get; private set; } = Choice.Cancel;

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        Result = Choice.Cancel;
        DialogResult = false;
    }

    private void OnMinimize(object sender, RoutedEventArgs e)
    {
        Result = Choice.MinimizeToTray;
        DialogResult = true;
    }

    private void OnExit(object sender, RoutedEventArgs e)
    {
        Result = Choice.ExitNow;
        DialogResult = true;
    }
}
