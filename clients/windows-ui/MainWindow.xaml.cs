using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Freefall.Ui.Services;

namespace Freefall.Ui;

public partial class MainWindow : Window
{
    private readonly AppState _state;
    private TrayIcon? _tray;

    public MainWindow(AppSettings settings)
    {
        InitializeComponent();

        _state = new AppState(settings);

        Home.Initialize(_state);
        SettingsPage.Initialize(_state);
        HistoryPage.Initialize(_state);

        Home.SettingsRequested += () => ShowPage(SettingsPage);
        Home.HistoryRequested += () => ShowPage(HistoryPage);
        Home.QuitRequested += Close;

        SettingsPage.BackRequested += GoHome;
        HistoryPage.BackRequested += GoHome;
        HistoryPage.AskAgainRequested += title =>
        {
            GoHome();
            Home.Prefill(title);
        };

        _state.SettingsChanged += ApplyTheme;

        Loaded += OnLoaded;
        PreviewKeyDown += OnPreviewKeyDown;
        Closing += OnClosing;

        try
        {
            _tray = new TrayIcon(this, RestoreFromTray, Close);
        }
        catch
        {
            // No notification area (or it refused the icon): the window still works.
            _tray = null;
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Keep the whole window on screen even on small displays.
        var work = SystemParameters.WorkArea;
        if (Height > work.Height - 24) Height = Math.Max(MinHeight, work.Height - 24);
        if (Width > work.Width - 24) Width = Math.Max(MinWidth, work.Width - 24);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        try
        {
            var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            source?.AddHook(WndProc);

            // Windows 11: rounded corners on the custom-chrome window.
            var hwnd = new WindowInteropHelper(this).Handle;
            int round = 2; // DWMWCP_ROUND
            _ = DwmSetWindowAttribute(hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, sizeof(int));
        }
        catch
        {
            // Older Windows: square corners are fine.
        }
    }

    private void ApplyTheme() => ThemeManager.Apply(_state.Settings.Theme);

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // WM_SETTINGCHANGE: the user flipped Windows' app theme or high contrast while we are open.
        if (msg == 0x001A)
        {
            var area = Marshal.PtrToStringUni(lParam) ?? "";
            if (area.Equals("ImmersiveColorSet", StringComparison.OrdinalIgnoreCase)
                || area.Equals("HighContrast", StringComparison.OrdinalIgnoreCase))
            {
                Dispatcher.BeginInvoke(() => ThemeManager.Apply(_state.Settings.Theme));
            }
        }
        return IntPtr.Zero;
    }

    private void ShowPage(FrameworkElement page)
    {
        Home.Visibility = ReferenceEquals(page, Home) ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = ReferenceEquals(page, SettingsPage) ? Visibility.Visible : Visibility.Collapsed;
        HistoryPage.Visibility = ReferenceEquals(page, HistoryPage) ? Visibility.Visible : Visibility.Collapsed;

        if (ReferenceEquals(page, SettingsPage)) SettingsPage.Activate();
        else if (ReferenceEquals(page, HistoryPage)) HistoryPage.Activate();
        else Home.OnShown();
    }

    private void GoHome() => ShowPage(Home);

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;

        if (Home.Visibility == Visibility.Visible)
        {
            if (Home.HandleEscape()) e.Handled = true;
            return;
        }

        GoHome();
        e.Handled = true;
    }

    private void CaptionBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            return;
        }
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            try { DragMove(); } catch (InvalidOperationException) { /* released before the drag began */ }
        }
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void RestoreFromTray()
    {
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Show();
        Activate();
        // A brief topmost flip brings the window in front of whatever has focus.
        Topmost = true;
        Topmost = false;
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        Home.CancelForClose();
        _tray?.Dispose();
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);
}
