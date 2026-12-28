using System.Runtime.InteropServices;
using OledCare.Native;

namespace OledCare.Core;

public sealed class TaskbarController
{
    private sealed record BarEntry(nint Hwnd, bool Primary, string Device, Win32.RECT Rect, int Edge);

    private static readonly HashSet<string> ShellPopupExes = new(StringComparer.OrdinalIgnoreCase)
    {
        "startmenuexperiencehost.exe",
        "shellexperiencehost.exe",
        "searchhost.exe",
        "searchapp.exe",
        "lockapp.exe",
    };

    private static readonly HashSet<string> ShellPopupClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "NotifyIconOverflowWindow",
        "TaskListThumbnailWnd",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "#32768",
    };

    private readonly RecoveryService _recovery;
    private string _mode = "off";
    private List<BarEntry> _bars = new();
    private double _lastScan;
    private readonly Dictionary<nint, double> _edgeEnter = new();
    private readonly Dictionary<nint, double> _leaveAt = new();
    private readonly HashSet<nint> _revealed = new();
    private readonly HashSet<nint> _hiddenByUs = new();

    public TaskbarController(RecoveryService recovery) => _recovery = recovery;

    public int ActiveHiddenCount => _hiddenByUs.Count(h => !_revealed.Contains(h));

    public static int GetAppBarState()
    {
        var abd = new Win32.APPBARDATA { cbSize = (uint)Marshal.SizeOf<Win32.APPBARDATA>() };
        return (int)Win32.SHAppBarMessage(Win32.ABM_GETSTATE, ref abd);
    }

    public static void SetAppBarState(int state)
    {
        var abd = new Win32.APPBARDATA
        {
            cbSize = (uint)Marshal.SizeOf<Win32.APPBARDATA>(),
            lParam = state,
        };
        Win32.SHAppBarMessage(Win32.ABM_SETSTATE, ref abd);
    }

    private static int GetPrimaryEdge()
    {
        var abd = new Win32.APPBARDATA { cbSize = (uint)Marshal.SizeOf<Win32.APPBARDATA>() };
        if (Win32.SHAppBarMessage(Win32.ABM_GETTASKBARPOS, ref abd) != 0 && abd.uEdge <= 3)
            return (int)abd.uEdge;
        return 3; // bottom
    }

    public void BackupOriginalState() => _recovery.RecordOnce("taskbar_appbar_state", GetAppBarState());

    public void RefreshHandles(double now = 0)
    {
        var bars = new List<BarEntry>();
        int primaryEdge = GetPrimaryEdge();
        var primary = Win32.FindWindowW("Shell_TrayWnd", null);
        if (primary != 0) bars.Add(Describe(primary, true, primaryEdge));

        var secs = new List<nint>();
        Win32.EnumWindows((hwnd, _) =>
        {
            if (Win32.GetClassName(hwnd) == "Shell_SecondaryTrayWnd") secs.Add(hwnd);
            return true;
        }, 0);
        foreach (var s in secs) bars.Add(Describe(s, false, primaryEdge));
        _bars = bars;
        _lastScan = now;
    }

    private static BarEntry Describe(nint hwnd, bool primary, int fallbackEdge)
    {
        Win32.GetWindowRect(hwnd, out var rc);
        string dev = "";
        Win32.RECT? monRect = null;
        var hm = Win32.MonitorFromWindow(hwnd, Win32.MONITOR_DEFAULTTONEAREST);
        if (hm != 0)
        {
            var mi = new Win32.MONITORINFOEXW { cbSize = (uint)Marshal.SizeOf<Win32.MONITORINFOEXW>() };
            if (Win32.GetMonitorInfoW(hm, ref mi))
            {
                dev = mi.szDevice ?? "";
                monRect = mi.rcMonitor;
            }
        }
        int edge = primary ? fallbackEdge : InferEdge(rc, monRect, fallbackEdge);
        return new BarEntry(hwnd, primary, dev, rc, edge);
    }

    private static int InferEdge(Win32.RECT rc, Win32.RECT? mon, int fallback)
    {
        int w = rc.Right - rc.Left, h = rc.Bottom - rc.Top;
        if (w <= 0 || h <= 0 || mon is null) return fallback;
        var m = mon.Value;
        if (w >= h) return Math.Abs(rc.Top - m.Top) < Math.Abs(rc.Bottom - m.Bottom) ? 1 : 3;
        return Math.Abs(rc.Left - m.Left) < Math.Abs(rc.Right - m.Right) ? 0 : 2;
    }

    public static void ShowAllTaskbars()
    {
        var primary = Win32.FindWindowW("Shell_TrayWnd", null);
        if (primary != 0 && !Win32.IsWindowVisible(primary)) Win32.ShowWindow(primary, Win32.SW_SHOW);
        Win32.EnumWindows((hwnd, _) =>
        {
            if (Win32.GetClassName(hwnd) == "Shell_SecondaryTrayWnd" && !Win32.IsWindowVisible(hwnd))
                Win32.ShowWindow(hwnd, Win32.SW_SHOW);
            return true;
        }, 0);
    }

    private static bool IsShellPopupForeground()
    {
        var fg = Win32.GetForegroundWindow();
        if (fg == 0) return false;
        var cls = Win32.GetClassName(fg);
        if (ShellPopupClasses.Contains(cls)) return true;
        var exe = Win32.GetProcessExeName(fg);
        if (ShellPopupExes.Contains(exe)) return true;
        return cls is "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow"
            && (exe.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase) || exe.Length == 0);
    }

    public void ApplyMode(string mode, HashSet<string>? targetDevices, double now)
    {
        if (mode is not ("off" or "native" or "aggressive")) mode = "off";
        if (mode != "off") BackupOriginalState();
        var prev = _mode;
        _mode = mode;
        RefreshHandles(now);

        if (mode == "off")
        {
            ShowAllHidden();
            if (_recovery.State.TaskbarAppbarState.HasValue)
                SetAppBarState(_recovery.State.TaskbarAppbarState.Value);
            _revealed.Clear();
            _edgeEnter.Clear();
            _leaveAt.Clear();
            return;
        }

        if (mode == "native")
        {
            ShowAllHidden();
            SetAppBarState(Win32.ABS_AUTOHIDE | Win32.ABS_ALWAYSONTOP);
            _revealed.Clear();
            return;
        }

        if (prev != "aggressive")
        {
            SetAppBarState(Win32.ABS_AUTOHIDE | Win32.ABS_ALWAYSONTOP);
            _revealed.Clear();
            _edgeEnter.Clear();
            _leaveAt.Clear();
        }

        foreach (var bar in _bars)
        {
            bool targeted = targetDevices is null || targetDevices.Count == 0 || targetDevices.Contains(bar.Device);
            if (!targeted && _hiddenByUs.Remove(bar.Hwnd))
                Win32.ShowWindow(bar.Hwnd, Win32.SW_SHOW);
        }
    }

    public void Update(
        double now,
        Win32.POINT cursor,
        List<MonitorInfo> monitors,
        HashSet<string>? targetDevices,
        TaskbarConfig cfg,
        bool isBlackout,
        bool paused)
    {
        if (paused)
        {
            if (_hiddenByUs.Count > 0) ShowAllHidden();
            return;
        }
        if (_mode != "aggressive") return;
        if (now - _lastScan > 4.0 || _bars.Count == 0) RefreshHandles(now);

        double revealDelay = cfg.RevealDelayMs / 1000.0;
        double hideDelay = cfg.HideDelayMs / 1000.0;
        int edgePx = cfg.EdgeTriggerPx;
        bool popupOpen = IsShellPopupForeground();

        foreach (var bar in _bars)
        {
            if (!Win32.IsWindow(bar.Hwnd)) continue;
            bool targeted = targetDevices is null || targetDevices.Count == 0 || targetDevices.Contains(bar.Device);
            if (!targeted) continue;

            if (isBlackout)
            {
                HideBar(bar.Hwnd);
                _revealed.Remove(bar.Hwnd);
                continue;
            }

            var mon = monitors.FirstOrDefault(m => m.Device.Equals(bar.Device, StringComparison.OrdinalIgnoreCase));
            if (mon is null) continue;

            if (popupOpen && mon.Contains(cursor.X, cursor.Y))
            {
                RevealBar(bar.Hwnd);
                _leaveAt.Remove(bar.Hwnd);
                continue;
            }

            bool atEdge = AtEdge(cursor.X, cursor.Y, mon, bar.Edge, edgePx);
            bool onBar = NearBar(cursor.X, cursor.Y, mon, bar.Edge, bar.Rect);

            if (_revealed.Contains(bar.Hwnd))
            {
                if (onBar || atEdge || popupOpen)
                {
                    _leaveAt.Remove(bar.Hwnd);
                }
                else
                {
                    if (!_leaveAt.TryGetValue(bar.Hwnd, out double left))
                        _leaveAt[bar.Hwnd] = now;
                    else if (now - left >= hideDelay)
                    {
                        HideBar(bar.Hwnd);
                        _revealed.Remove(bar.Hwnd);
                        _leaveAt.Remove(bar.Hwnd);
                    }
                }
            }
            else
            {
                if (atEdge)
                {
                    if (!_edgeEnter.TryGetValue(bar.Hwnd, out double entered))
                        _edgeEnter[bar.Hwnd] = now;
                    else if (now - entered >= revealDelay)
                    {
                        RevealBar(bar.Hwnd);
                        _edgeEnter.Remove(bar.Hwnd);
                    }
                }
                else
                {
                    _edgeEnter.Remove(bar.Hwnd);
                    if (Win32.IsWindowVisible(bar.Hwnd)) HideBar(bar.Hwnd);
                }
            }
        }
    }

    private void RevealBar(nint hwnd)
    {
        if (!Win32.IsWindowVisible(hwnd)) Win32.ShowWindow(hwnd, Win32.SW_SHOWNA);
        _revealed.Add(hwnd);
    }

    private void HideBar(nint hwnd)
    {
        if (Win32.IsWindowVisible(hwnd)) Win32.ShowWindow(hwnd, Win32.SW_HIDE);
        _hiddenByUs.Add(hwnd);
    }

    private void ShowAllHidden()
    {
        foreach (var h in _hiddenByUs.ToList())
            if (Win32.IsWindow(h)) Win32.ShowWindow(h, Win32.SW_SHOW);
        _hiddenByUs.Clear();
        ShowAllTaskbars();
    }

    private static bool AtEdge(int cx, int cy, MonitorInfo m, int edge, int px)
    {
        if (!m.Contains(cx, cy)) return false;
        return edge switch
        {
            0 => cx < m.X + px,
            1 => cy < m.Y + px,
            2 => cx >= m.Right - px,
            _ => cy >= m.Bottom - px,
        };
    }

    private static bool NearBar(int cx, int cy, MonitorInfo m, int edge, Win32.RECT r)
    {
        if (!m.Contains(cx, cy)) return false;
        const int margin = 16;
        int bw = Math.Max(48, r.Right - r.Left);
        int bh = Math.Max(48, r.Bottom - r.Top);
        return edge switch
        {
            0 => cx < m.X + bw + margin,
            1 => cy < m.Y + bh + margin,
            2 => cx >= m.Right - bw - margin,
            _ => cy >= m.Bottom - bh - margin,
        };
    }

    public void Restore()
    {
        ShowAllHidden();
        if (_recovery.State.TaskbarAppbarState.HasValue)
            SetAppBarState(_recovery.State.TaskbarAppbarState.Value);
        _revealed.Clear();
        _edgeEnter.Clear();
        _leaveAt.Clear();
        _mode = "off";
    }
}
