using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Freefall.Ui.Services;

/// <summary>
/// The notification-area icon: left click opens the window, right click shows
/// "Open Freefall" and "Quit". Win32 Shell_NotifyIcon, no extra package.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private const uint NIM_ADD = 0, NIM_MODIFY = 1, NIM_DELETE = 2;
    private const uint NIF_MESSAGE = 1, NIF_ICON = 2, NIF_TIP = 4;
    private const uint WM_APP = 0x8000;
    private const uint CALLBACK = WM_APP + 1;
    private const uint WM_COMMAND = 0x0111;
    private const uint WM_LBUTTONUP = 0x0202, WM_LBUTTONDBLCLK = 0x0203, WM_RBUTTONUP = 0x0205, WM_CONTEXTMENU = 0x007B;
    private const uint MF_STRING = 0x0000;
    private const uint TPM_RIGHTBUTTON = 0x0002, TPM_BOTTOMALIGN = 0x0020, TPM_RETURNCMD = 0x0100;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATAW
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public uint uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    private readonly Action _onOpen;
    private readonly Action _onQuit;
    private IntPtr _hwnd;
    private IntPtr _icon;
    private bool _iconExtracted;
    private HwndSource? _source;
    private uint _taskbarCreated;
    private bool _added;
    private bool _disposed;

    public TrayIcon(Window window, Action onOpen, Action onQuit)
    {
        _onOpen = onOpen;
        _onQuit = onQuit;
        var helper = new WindowInteropHelper(window);
        _hwnd = helper.Handle;
        if (_hwnd == IntPtr.Zero)
        {
            // The window is not shown yet: attach once it is.
            window.SourceInitialized += (_, _) => Attach(window);
        }
        else
        {
            Attach(window);
        }
    }

    private void Attach(Window window)
    {
        _hwnd = new WindowInteropHelper(window).Handle;
        _source = HwndSource.FromHwnd(_hwnd);
        _source?.AddHook(WndProc);
        _taskbarCreated = RegisterWindowMessageW("TaskbarCreated");

        var exe = Environment.ProcessPath ?? "";
        _icon = LoadAppIcon(exe);
        _iconExtracted = _icon != IntPtr.Zero;
        if (_icon == IntPtr.Zero) _icon = LoadIconW(GetModuleHandleW(null), (IntPtr)32512);

        var data = NewData();
        data.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP;
        data.uCallbackMessage = CALLBACK;
        data.hIcon = _icon;
        data.szTip = "Freefall";
        _added = Shell_NotifyIconW(NIM_ADD, ref data);
    }

    private NOTIFYICONDATAW NewData() => new()
    {
        cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
        hWnd = _hwnd,
        uID = 1,
        szTip = "",
        szInfo = "",
        szInfoTitle = "",
    };

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (_taskbarCreated != 0 && msg == (int)_taskbarCreated)
        {
            // Explorer restarted: put the icon back.
            var again = NewData();
            again.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP;
            again.uCallbackMessage = CALLBACK;
            again.hIcon = _icon;
            again.szTip = "Freefall";
            _added = Shell_NotifyIconW(NIM_ADD, ref again);
            return IntPtr.Zero;
        }

        if (msg == (int)CALLBACK)
        {
            var evt = (uint)(lParam.ToInt64() & 0xFFFF);
            if (evt is WM_LBUTTONUP or WM_LBUTTONDBLCLK)
            {
                _onOpen();
                handled = true;
            }
            else if (evt is WM_RBUTTONUP or WM_CONTEXTMENU)
            {
                ShowMenu();
                handled = true;
            }
            return IntPtr.Zero;
        }

        if (msg == (int)WM_COMMAND)
        {
            var id = (int)(wParam.ToInt64() & 0xFFFF);
            if (id == 1) _onOpen();
            else if (id == 2) _onQuit();
            handled = true;
            return IntPtr.Zero;
        }

        return IntPtr.Zero;
    }

    private void ShowMenu()
    {
        GetCursorPos(out var pt);
        var menu = CreatePopupMenu();
        if (menu == IntPtr.Zero) return;
        try
        {
            AppendMenuW(menu, MF_STRING, 1, "Open Freefall");
            AppendMenuW(menu, MF_STRING, 2, "Quit Freefall");
            SetForegroundWindow(_hwnd);
            var cmd = TrackPopupMenu(menu, TPM_RIGHTBUTTON | TPM_BOTTOMALIGN | TPM_RETURNCMD, pt.X, pt.Y, 0, _hwnd, IntPtr.Zero);
            PostMessageW(_hwnd, 0x0000 /* WM_NULL */, IntPtr.Zero, IntPtr.Zero);
            if (cmd == 1) _onOpen();
            else if (cmd == 2) _onQuit();
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_added)
        {
            var data = NewData();
            Shell_NotifyIconW(NIM_DELETE, ref data);
            _added = false;
        }
        _source?.RemoveHook(WndProc);
        if (_iconExtracted && _icon != IntPtr.Zero)
        {
            DestroyIcon(_icon);
            _icon = IntPtr.Zero;
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIconW(uint message, ref NOTIFYICONDATAW data);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconExW(string szFileName, int nIconIndex, out IntPtr phiconLarge, out IntPtr phiconSmall, uint nIcons);

    [DllImport("user32.dll")]
    private static extern IntPtr LoadIconW(IntPtr hInstance, IntPtr lpIconName);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandleW(string? lpModuleName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessageW(string lpString);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenuW(IntPtr hMenu, uint uFlags, nuint uIDNewItem, string lpNewItem);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenu(IntPtr hMenu, uint uFlags, int x, int y, int nReserved, IntPtr hWnd, IntPtr prcRect);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    /// <summary>The app's own icon (the drop) from the exe's resources.</summary>
    private static IntPtr LoadAppIcon(string exe)
    {
        if (string.IsNullOrEmpty(exe)) return IntPtr.Zero;
        try
        {
            if (ExtractIconExW(exe, 0, out var large, out var small, 1) == 0) return IntPtr.Zero;
            if (small != IntPtr.Zero)
            {
                if (large != IntPtr.Zero) DestroyIcon(large);
                return small;
            }
            return large;
        }
        catch
        {
            return IntPtr.Zero;
        }
    }
}
