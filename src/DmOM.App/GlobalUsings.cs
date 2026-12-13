// WinForms and WPF share several type names; DmOM is a WPF app that only borrows
// the tray icon from WinForms, so the WPF types win at the global level.
global using System.IO;
global using System.Linq;
global using System.Collections.Generic;
global using System.Threading;
global using System.Threading.Tasks;
global using Application = System.Windows.Application;
global using Window = System.Windows.Window;
global using WindowState = System.Windows.WindowState;
global using UserControl = System.Windows.Controls.UserControl;
global using MessageBox = System.Windows.MessageBox;
global using MessageBoxResult = System.Windows.MessageBoxResult;
global using MessageBoxButton = System.Windows.MessageBoxButton;
global using MessageBoxImage = System.Windows.MessageBoxImage;
global using Clipboard = System.Windows.Clipboard;
global using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
global using OpenFolderDialog = Microsoft.Win32.OpenFolderDialog;
