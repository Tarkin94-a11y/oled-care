using System.Runtime.InteropServices;
using OledCare.Native;

namespace OledCare.Core;

public sealed record ForegroundInfo(nint Hwnd, string Exe, string ClassName, bool Fullscreen);

public sealed class OverlayManager : IDisposable
{
    private const string ClassBlack = "OledCareNativeOverlayBlack";
    private const string ClassClock = "OledCareNativeOverlayClock";
    private const string ClassOsd = "OledCareNativeOverlayOsd";

    private static readonly HashSet<string> ShellIgnoreClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
        "NotifyIconOverflowWindow", "TaskListThumbnailWnd", "XamlExplorerHostIslandWindow",
        "MultitaskingViewFrame", "ForegroundStaging",
        Storage.DaemonWindowClass, ClassBlack, ClassClock, ClassOsd, "OledCareNativeZonePicker",
    };

    private sealed class Surface
    {
        public nint Hwnd;
        public bool Topmost;
        public bool Visible;
        public int Alpha = -1;
        public int X, Y, W, H;
        public nint ZAfter;

        public Surface(string className, bool topmost)
        {
            Topmost = topmost;
            uint ex = Win32.WS_EX_LAYERED | Win32.WS_EX_TRANSPARENT | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE;
            if (topmost) ex |= Win32.WS_EX_TOPMOST;
            Hwnd = Win32.CreateWindowExW(ex, className, "OledCareOverlay", Win32.WS_POPUP, 0, 0, 1, 1, 0, 0, Win32.GetModuleHandleW(null), 0);
        }

        public void Show(int x, int y, int w, int h, double opacity, nint zAfter = 0)
        {
            if (Hwnd == 0 || w <= 0 || h <= 0) return;
            int alpha = Math.Clamp((int)Math.Round(opacity * 255.0), 1, 255);
            if (alpha != Alpha)
            {
                Win32.SetLayeredWindowAttributes(Hwnd, 0, (byte)alpha, Win32.LWA_ALPHA);
                Alpha = alpha;
            }
            nint insert = zAfter != 0 ? zAfter : (Topmost ? Win32.HWND_TOPMOST : 0);
            if (!Visible || x != X || y != Y || w != W || h != H || (!Topmost && insert != ZAfter))
            {
                Win32.SetWindowPos(Hwnd, insert, x, y, w, h, Win32.SWP_NOACTIVATE | Win32.SWP_SHOWWINDOW);
                X = x; Y = y; W = w; H = h; ZAfter = insert; Visible = true;
            }
        }

        public void Hide()
        {
            if (Hwnd != 0 && Visible)
            {
                Win32.ShowWindow(Hwnd, Win32.SW_HIDE);
                Visible = false;
                ZAfter = 0;
            }
        }

        public void Destroy()
        {
            if (Hwnd != 0)
            {
                Win32.DestroyWindow(Hwnd);
                Hwnd = 0;
                Visible = false;
            }
        }
    }

    private readonly nint _blackBrush;
    private readonly nint _osdBgBrush;
    private readonly nint _osdBorderBrush;
    private readonly nint _osdBarBgBrush;
    private readonly nint _osdBarFgBrush;
    private readonly nint _clockFont;
    private readonly nint _subFont;
    private readonly nint _osdFont;
    private readonly Win32.WndProc _blackProc;
    private readonly Win32.WndProc _clockProc;
    private readonly Win32.WndProc _osdProc;

    private readonly Dictionary<string, Surface> _dimSurfaces = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Surface> _focusSurfaces = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Surface> _zoneSurfaces = new(StringComparer.OrdinalIgnoreCase);
    private Surface? _osdSurface;
    private string _osdText = "";
    private int _osdPercent;
    private double _osdHideAtS;
    private readonly HashSet<nint> _ownedCache = new();
    private readonly HashSet<string> _activeDevCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _wantedZoneCache = new();
    private readonly List<string> _removeKeyCache = new();

    private bool _clockEnabled;
    private int _clockLevel = 28;
    private string _clockText = "";
    private string _clockSub = "";
    private int _clockPhase;
    private double _lastShift;
    private string _lastMinute = "";
    private bool _disposed;

    public OverlayManager()
    {
        _blackBrush = Win32.CreateSolidBrush(Win32.Rgb(0, 0, 0));
        _osdBgBrush = Win32.CreateSolidBrush(Win32.Rgb(10, 14, 20));
        _osdBorderBrush = Win32.CreateSolidBrush(Win32.Rgb(45, 212, 191));
        _osdBarBgBrush = Win32.CreateSolidBrush(Win32.Rgb(28, 36, 51));
        _osdBarFgBrush = Win32.CreateSolidBrush(Win32.Rgb(45, 212, 191));
        _clockFont = Win32.CreateFontW(-56, 0, 0, 0, Win32.FW_LIGHT, 0, 0, 0, Win32.DEFAULT_CHARSET, 0, 0, Win32.ANTIALIASED_QUALITY, 0, "Segoe UI Variable Display");
        _subFont = Win32.CreateFontW(-16, 0, 0, 0, Win32.FW_NORMAL, 0, 0, 0, Win32.DEFAULT_CHARSET, 0, 0, Win32.ANTIALIASED_QUALITY, 0, "Segoe UI Variable Text");
        _osdFont = Win32.CreateFontW(-17, 0, 0, 0, Win32.FW_SEMIBOLD, 0, 0, 0, Win32.DEFAULT_CHARSET, 0, 0, Win32.ANTIALIASED_QUALITY, 0, "Segoe UI Variable Display");

        _blackProc = BlackWndProc;
        _clockProc = ClockWndProc;
        _osdProc = OsdWndProc;
        RegisterClass(ClassBlack, _blackProc);
        RegisterClass(ClassClock, _clockProc);
        RegisterClass(ClassOsd, _osdProc);
    }

    private void RegisterClass(string name, Win32.WndProc proc)
    {
        var wc = new Win32.WNDCLASSEXW
        {
            cbSize = (uint)Marshal.SizeOf<Win32.WNDCLASSEXW>(),
            lpfnWndProc = proc,
            hInstance = Win32.GetModuleHandleW(null),
            hbrBackground = _blackBrush,
            lpszClassName = name,
        };
        Win32.RegisterClassExW(ref wc);
    }

    private nint BlackWndProc(nint hwnd, uint msg, nuint wParam, nint lParam)
    {
        if (msg == Win32.WM_NCHITTEST) return Win32.HTTRANSPARENT;
        if (msg == Win32.WM_ERASEBKGND)
        {
            Win32.GetClientRect(hwnd, out var rc);
            Win32.FillRect((nint)wParam, ref rc, _blackBrush);
            return 1;
        }
        if (msg == Win32.WM_PAINT)
        {
            var hdc = Win32.BeginPaint(hwnd, out var ps);
            if (hdc != 0) Win32.FillRect(hdc, ref ps.rcPaint, _blackBrush);
            Win32.EndPaint(hwnd, ref ps);
            return 0;
        }
        return Win32.DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    private nint ClockWndProc(nint hwnd, uint msg, nuint wParam, nint lParam)
    {
        if (msg == Win32.WM_NCHITTEST) return Win32.HTTRANSPARENT;
        if (msg == Win32.WM_ERASEBKGND) return 1;
        if (msg == Win32.WM_PAINT)
        {
            var hdc = Win32.BeginPaint(hwnd, out var ps);
            if (hdc != 0)
            {
                Win32.GetClientRect(hwnd, out var rc);
                Win32.FillRect(hdc, ref rc, _blackBrush);

                if (_clockEnabled && _clockText.Length > 0)
                {
                    int w = Math.Max(1, rc.Right - rc.Left);
                    int h = Math.Max(1, rc.Bottom - rc.Top);
                    double angle = _clockPhase * 0.87;
                    int cx = (int)(w * (0.5 + 0.28 * Math.Sin(angle)));
                    int cy = (int)(h * (0.5 + 0.24 * Math.Cos(angle * 0.71)));

                    int lvl = Math.Clamp(_clockLevel, 10, 90);
                    int subLvl = Math.Max(8, (int)(lvl * 0.7));
                    Win32.SetBkMode(hdc, Win32.TRANSPARENT);

                    var old = Win32.SelectObject(hdc, _clockFont);
                    Win32.SetTextColor(hdc, Win32.Rgb(lvl, lvl, lvl + 4));
                    var tr = new Win32.RECT(cx - 180, cy - 42, cx + 180, cy + 20);
                    Win32.DrawTextW(hdc, _clockText, -1, ref tr, Win32.DT_CENTER | Win32.DT_VCENTER | Win32.DT_SINGLELINE | Win32.DT_NOCLIP);

                    Win32.SelectObject(hdc, _subFont);
                    Win32.SetTextColor(hdc, Win32.Rgb(subLvl, subLvl, subLvl + 3));
                    var sr = new Win32.RECT(cx - 240, cy + 22, cx + 240, cy + 50);
                    Win32.DrawTextW(hdc, _clockSub, -1, ref sr, Win32.DT_CENTER | Win32.DT_VCENTER | Win32.DT_SINGLELINE | Win32.DT_NOCLIP);
                    Win32.SelectObject(hdc, old);
                }
            }
            Win32.EndPaint(hwnd, ref ps);
            return 0;
        }
        return Win32.DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    private nint OsdWndProc(nint hwnd, uint msg, nuint wParam, nint lParam)
    {
        if (msg == Win32.WM_NCHITTEST) return Win32.HTTRANSPARENT;
        if (msg == Win32.WM_ERASEBKGND) return 1;
        if (msg == Win32.WM_PAINT)
        {
            var hdc = Win32.BeginPaint(hwnd, out var ps);
            if (hdc != 0)
            {
                Win32.GetClientRect(hwnd, out var rc);
                Win32.FillRect(hdc, ref rc, _osdBgBrush);
                Win32.FrameRect(hdc, ref rc, _osdBorderBrush);

                Win32.SetBkMode(hdc, Win32.TRANSPARENT);
                var old = Win32.SelectObject(hdc, _osdFont);
                Win32.SetTextColor(hdc, Win32.Rgb(235, 242, 248));
                var tr = new Win32.RECT(14, 9, rc.Right - 14, 34);
                Win32.DrawTextW(hdc, _osdText, -1, ref tr, Win32.DT_CENTER | Win32.DT_VCENTER | Win32.DT_SINGLELINE);
                Win32.SelectObject(hdc, old);

                int barLeft = 18, barRight = rc.Right - 18, barTop = rc.Bottom - 16, barBottom = rc.Bottom - 10;
                var bgBar = new Win32.RECT(barLeft, barTop, barRight, barBottom);
                Win32.FillRect(hdc, ref bgBar, _osdBarBgBrush);
                int fillW = (int)Math.Round((barRight - barLeft) * (Math.Clamp(_osdPercent, 0, 100) / 100.0));
                if (fillW > 0)
                {
                    var fgBar = new Win32.RECT(barLeft, barTop, barLeft + fillW, barBottom);
                    Win32.FillRect(hdc, ref fgBar, _osdBarFgBrush);
                }
            }
            Win32.EndPaint(hwnd, ref ps);
            return 0;
        }
        return Win32.DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    public void ShowBrightnessOsd(MonitorInfo mon, int percent, double nowS)
    {
        _osdPercent = Math.Clamp(percent, 0, 100);
        _osdText = $"{L.T("Brightness", "Jas")}: {_osdPercent} %";
        _osdHideAtS = nowS + 1.4;
        _osdSurface ??= new Surface(ClassOsd, topmost: true);
        const int w = 220, h = 58;
        int x = mon.X + (mon.W - w) / 2;
        int y = mon.Bottom - h - 76;
        _osdSurface.Show(x, y, w, h, 0.94);
        if (_osdSurface.Hwnd != 0) Win32.InvalidateRect(_osdSurface.Hwnd, 0, true);
    }

    public bool IsOsdVisible => _osdSurface is { Visible: true };

    public void UpdateOsd(double nowS)
    {
        if (_osdSurface is { Visible: true } && nowS >= _osdHideAtS)
            _osdSurface.Hide();
    }

    public HashSet<nint> OwnedHwnds()
    {
        _ownedCache.Clear();
        foreach (var s in _dimSurfaces.Values) if (s.Hwnd != 0) _ownedCache.Add(s.Hwnd);
        foreach (var s in _focusSurfaces.Values) if (s.Hwnd != 0) _ownedCache.Add(s.Hwnd);
        foreach (var s in _zoneSurfaces.Values) if (s.Hwnd != 0) _ownedCache.Add(s.Hwnd);
        if (_osdSurface is { Hwnd: not 0 }) _ownedCache.Add(_osdSurface.Hwnd);
        return _ownedCache;
    }

    private nint _lastForeground;
    private uint _lastPid;
    private string _lastExe = "";
    private long _refreshNameAt;

    public ForegroundInfo InspectForeground(List<MonitorInfo> monitors, HashSet<nint> ownHwnds)
    {
        var fg = Win32.GetForegroundWindow();
        if (fg == 0) return new(0, "", "", false);
        if (ownHwnds.Contains(fg)) return new(fg, "", "OledCare", false);
        var cls = Win32.GetClassName(fg);
        Win32.GetWindowThreadProcessId(fg, out uint pid);
        long now = Environment.TickCount64;
        if (_lastForeground != fg || _lastPid != pid || now >= _refreshNameAt)
        {
            _lastForeground = fg;
            _lastPid = pid;
            _lastExe = Win32.GetProcessExeName(fg).ToLowerInvariant();
            _refreshNameAt = now + 10000;
        }
        var exe = _lastExe;
        if (ShellIgnoreClasses.Contains(cls) || Win32.IsIconic(fg) || Win32.IsWindowCloaked(fg))
            return new(fg, exe, cls, false);

        bool fs = false;
        if (Win32.TryGetExtendedFrameBounds(fg, out var b))
        {
            int w = b.Right - b.Left, h = b.Bottom - b.Top;
            foreach (var m in monitors)
            {
                if (b.Left <= m.X + 2 && b.Top <= m.Y + 2 && b.Right >= m.Right - 2 && b.Bottom >= m.Bottom - 2
                    && w >= m.W - 4 && h >= m.H - 4)
                {
                    fs = true;
                    break;
                }
            }
        }
        return new(fg, exe, cls, fs);
    }

    public void UpdateIdle(double now, List<MonitorInfo> targets, double opacity, bool blackout, bool showClock, int clockLevel, int shiftSeconds)
    {
        if (opacity <= 0)
        {
            foreach (var s in _dimSurfaces.Values) s.Hide();
            _clockEnabled = false;
            return;
        }

        _activeDevCache.Clear();
        foreach (var m in targets) _activeDevCache.Add(m.Device);
        _removeKeyCache.Clear();
        foreach (var k in _dimSurfaces.Keys) if (!_activeDevCache.Contains(k)) _removeKeyCache.Add(k);
        foreach (var dev in _removeKeyCache)
        {
            _dimSurfaces[dev].Destroy();
            _dimSurfaces.Remove(dev);
        }

        bool repaint = false;
        bool wantClock = blackout && showClock;
        if (wantClock != _clockEnabled || clockLevel != _clockLevel)
        {
            _clockEnabled = wantClock;
            _clockLevel = clockLevel;
            repaint = true;
        }
        if (wantClock)
        {
            var dt = DateTime.Now;
            var hm = dt.ToString("HH:mm");
            if (hm != _lastMinute)
            {
                _lastMinute = hm;
                _clockText = hm;
                _clockSub = L.T($"OLED Care • {dt:yyyy-MM-dd} • Move mouse to wake", $"OLED Care • {dt:dd.MM.yyyy} • Pohyb myší probudí");
                repaint = true;
            }
            if (_lastShift == 0 || now - _lastShift >= Math.Max(10, shiftSeconds))
            {
                _clockPhase++;
                _lastShift = now;
                repaint = true;
            }
        }

        double eff = blackout ? 1.0 : Math.Clamp(opacity, 0.05, 0.98);
        foreach (var m in targets)
        {
            if (!_dimSurfaces.TryGetValue(m.Device, out var s))
            {
                s = new Surface(ClassClock, topmost: true);
                _dimSurfaces[m.Device] = s;
            }
            bool wasVis = s.Visible;
            s.Show(m.X, m.Y, m.W, m.H, eff);
            if (s.Hwnd != 0 && (repaint || !wasVis)) Win32.InvalidateRect(s.Hwnd, 0, true);
        }
    }

    public void UpdateFocus(bool enabled, double opacity, List<MonitorInfo> targets, ForegroundInfo fg, bool disableFs, List<string> excluded, bool suppress, HashSet<nint>? ownHwnds = null)
    {
        var owned = ownHwnds ?? OwnedHwnds();
        if (!enabled || suppress || opacity <= 0.01 || (disableFs && fg.Fullscreen) || fg.Hwnd == 0
            || ShellIgnoreClasses.Contains(fg.ClassName) || excluded.Contains(fg.Exe) || owned.Contains(fg.Hwnd)
            || !Win32.IsWindow(fg.Hwnd) || Win32.IsIconic(fg.Hwnd))
        {
            foreach (var s in _focusSurfaces.Values) s.Hide();
            return;
        }

        var root = Win32.GetAncestor(fg.Hwnd, Win32.GA_ROOTOWNER);
        var anchor = (root != 0 && !ShellIgnoreClasses.Contains(Win32.GetClassName(root))) ? root : fg.Hwnd;

        _activeDevCache.Clear();
        foreach (var m in targets) _activeDevCache.Add(m.Device);
        _removeKeyCache.Clear();
        foreach (var k in _focusSurfaces.Keys) if (!_activeDevCache.Contains(k)) _removeKeyCache.Add(k);
        foreach (var dev in _removeKeyCache)
        {
            _focusSurfaces[dev].Destroy();
            _focusSurfaces.Remove(dev);
        }
        foreach (var m in targets)
        {
            if (!_focusSurfaces.TryGetValue(m.Device, out var s))
            {
                s = new Surface(ClassBlack, topmost: false);
                _focusSurfaces[m.Device] = s;
            }
            s.Show(m.X, m.Y, m.W, m.H, opacity, anchor);
        }
    }

    public void UpdateZones(bool enabled, List<DimZone> zones, bool suppress)
    {
        if (!enabled || suppress)
        {
            foreach (var s in _zoneSurfaces.Values) s.Hide();
            return;
        }
        _wantedZoneCache.Clear();
        foreach (var z in zones)
        {
            if (!z.Enabled) continue;
            _wantedZoneCache.Add(z.Id);
            if (!_zoneSurfaces.TryGetValue(z.Id, out var s))
            {
                s = new Surface(ClassBlack, topmost: true);
                _zoneSurfaces[z.Id] = s;
            }
            s.Show(z.X, z.Y, z.W, z.H, z.Opacity);
        }
        _removeKeyCache.Clear();
        foreach (var k in _zoneSurfaces.Keys) if (!_wantedZoneCache.Contains(k)) _removeKeyCache.Add(k);
        foreach (var id in _removeKeyCache)
        {
            _zoneSurfaces[id].Destroy();
            _zoneSurfaces.Remove(id);
        }
    }

    public void HideAll()
    {
        foreach (var s in _dimSurfaces.Values) s.Hide();
        foreach (var s in _focusSurfaces.Values) s.Hide();
        foreach (var s in _zoneSurfaces.Values) s.Hide();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (var s in _dimSurfaces.Values) s.Destroy();
        foreach (var s in _focusSurfaces.Values) s.Destroy();
        foreach (var s in _zoneSurfaces.Values) s.Destroy();
        _osdSurface?.Destroy();
        _osdSurface = null;
        _dimSurfaces.Clear(); _focusSurfaces.Clear(); _zoneSurfaces.Clear();
        Win32.DeleteObject(_clockFont);
        Win32.DeleteObject(_subFont);
        Win32.DeleteObject(_osdFont);
        Win32.DeleteObject(_blackBrush);
        Win32.DeleteObject(_osdBgBrush);
        Win32.DeleteObject(_osdBorderBrush);
        Win32.DeleteObject(_osdBarBgBrush);
        Win32.DeleteObject(_osdBarFgBrush);
    }
}
