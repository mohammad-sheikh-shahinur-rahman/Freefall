using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using Freefall.Ui.Services;

namespace Freefall.Ui;

public partial class App : Application
{
    private Mutex? _instanceMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        // --self-test runs the decision logic and exits; no window, no engine.
        if (e.Args.Contains("--self-test"))
        {
            var code = SelfTest.Run();
            Shutdown(code);
            return;
        }

        _instanceMutex = new Mutex(initiallyOwned: true, @"Local\Freefall.Ui.SingleInstance", out var first);
        if (!first)
        {
            // Bring the window that already runs to the front and leave.
            var existing = FindWindowW(null, "Freefall");
            if (existing != IntPtr.Zero)
            {
                ShowWindow(existing, SW_RESTORE);
                SetForegroundWindow(existing);
            }
            Shutdown(0);
            return;
        }

        var settings = SettingsStore.Load();
        ThemeManager.Apply(settings.Theme);

        base.OnStartup(e);

        var window = new MainWindow(settings);
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }

    private const int SW_RESTORE = 9;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowW(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}
