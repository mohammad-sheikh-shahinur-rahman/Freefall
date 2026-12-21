using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Freefall.Ui.Engine;

/// <summary>A visible app the Background mode could be bound to.</summary>
public sealed record AppWindow(string Exe, string Title)
{
    public string Label => string.IsNullOrWhiteSpace(Title) ? Exe : $"{Exe} — {Title}";
}

/// <summary>
/// Lists the visible top-level apps for the Background mode's target picker.
/// Uses the same exclusions the engine applies (winlist.rs): the shell, the
/// Store-app frame ApplicationFrameHost, and Windows Terminal (its tabs can
/// hold other programs, so the engine refuses it).
/// </summary>
public static class WindowList
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    private const int DWMWA_CLOAKED = 14;

    private static readonly HashSet<string> RefusedClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Progman", "WorkerW", "Button",
        "Windows.UI.Core.CoreWindow", "ApplicationManager_DesktopShellWindow",
        "MultitaskingViewFrame", "ForegroundStaging", "XamlExplorerHostIslandWindow",
        "EdgeUiInputTopWndClass", "SysShadow", "tooltips_class32", "IME", "MSCTFIME UI",
    };

    private static readonly HashSet<string> RefusedExes = new(StringComparer.OrdinalIgnoreCase)
    {
        "ApplicationFrameHost.exe", "WindowsTerminal.exe", "TextInputHost.exe",
        "StartMenuExperienceHost.exe", "ShellExperienceHost.exe", "SearchHost.exe",
        "SearchApp.exe", "LockApp.exe", "SystemSettings.exe", "Taskmgr.exe",
        "Freefall.exe", "freefall-windows.exe",
    };

    public static List<AppWindow> VisibleApps()
    {
        var byExe = new Dictionary<string, AppWindow>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>();
        var ownPid = (uint)Environment.ProcessId;

        EnumWindows((hwnd, _) =>
        {
            try
            {
                if (!IsWindowVisible(hwnd)) return true;
                var exStyle = GetWindowLongPtrW(hwnd, GWL_EXSTYLE);
                if ((exStyle.ToInt64() & WS_EX_TOOLWINDOW) != 0) return true;
                if (DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;

                var title = WindowTitle(hwnd);
                if (string.IsNullOrWhiteSpace(title)) return true;

                var cls = ClassName(hwnd);
                if (RefusedClasses.Contains(cls)) return true;

                GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid == 0 || pid == ownPid) return true;

                var exe = ProcessNameOf(pid);
                if (exe is null || RefusedExes.Contains(exe)) return true;
                if (exe.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase)) return true;

                if (!byExe.ContainsKey(exe))
                {
                    byExe[exe] = new AppWindow(exe, title.Trim());
                    order.Add(exe);
                }
            }
            catch
            {
                // A window that closed while we looked at it: skip it.
            }
            return true;
        }, IntPtr.Zero);

        return order.Select(exe => byExe[exe]).ToList();
    }

    private static string WindowTitle(IntPtr hwnd)
    {
        var length = GetWindowTextLengthW(hwnd);
        if (length <= 0) return "";
        var sb = new StringBuilder(length + 1);
        GetWindowTextW(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    private static string ClassName(IntPtr hwnd)
    {
        var sb = new StringBuilder(128);
        GetClassNameW(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    private static string? ProcessNameOf(uint pid)
    {
        var h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (h == IntPtr.Zero) return null;
        try
        {
            var sb = new StringBuilder(1024);
            int size = sb.Capacity;
            if (!QueryFullProcessImageNameW(h, 0, sb, ref size)) return null;
            return Path.GetFileName(sb.ToString());
        }
        finally
        {
            CloseHandle(h);
        }
    }

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextW(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLengthW(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassNameW(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtrW(IntPtr hWnd, int nIndex);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryFullProcessImageNameW(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref int lpdwSize);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr hObject);
}
