using System.Runtime.InteropServices;
using OledCare.Native;

namespace OledCare.Core;

public enum TrayAction
{
    None = 0,
    OpenSettings = 1,
    ToggleBlackout = 2,
    ToggleIcons = 3,
    TaskbarOff = 4,
    TaskbarNative = 5,
    TaskbarAggressive = 6,
    ToggleFocusDim = 7,
    ToggleZones = 8,
    PickZone = 9,
    ToggleWallpaper = 10,
    ResetSession = 11,
    Pause15m = 12,
    Pause60m = 13,
    Resume = 14,
    PanicRestore = 15,
    BrightnessUp = 16,
    BrightnessDown = 17,
    BrightnessPresetBase = 200, // 200..300 => exact brightness percent 0..100
    Exit = 99,
}

public sealed class TrayIcon : IDisposable
{
    private readonly nint _hwnd;
    private nint _hIcon;
    private bool _added;
    private string _lastTip = "";

    public TrayIcon(nint hwnd)
    {
        _hwnd = hwnd;
        _hIcon = LoadEmbeddedIcon();
    }

    private static nint LoadEmbeddedIcon()
    {
        var exe = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
        {
            uint extracted = Win32.ExtractIconExW(exe!, 0, out var lg, out var sm, 1);
            if (extracted > 0 && (sm != 0 || lg != 0))
            {
                if (lg != 0 && sm != 0) Win32.DestroyIcon(lg);
                return sm != 0 ? sm : lg;
            }
        }
        var fallback = Path.Combine(Storage.AssetsDir, "oled_care.ico");
        if (File.Exists(fallback))
            return Win32.LoadImageW(0, fallback, Win32.IMAGE_ICON, 32, 32, Win32.LR_LOADFROMFILE);
        return 0;
    }

    private Win32.NOTIFYICONDATAW MakeData() => new()
    {
        cbSize = (uint)Marshal.SizeOf<Win32.NOTIFYICONDATAW>(),
        hWnd = _hwnd,
        uID = 1,
        szTip = "",
        szInfo = "",
        szInfoTitle = "",
    };

    public void Add(string tooltip = "OLED Care — Active")
    {
        var nid = MakeData();
        nid.uFlags = Win32.NIF_MESSAGE | Win32.NIF_ICON | Win32.NIF_TIP;
        nid.uCallbackMessage = Win32.WM_TRAYICON;
        nid.hIcon = _hIcon;
        nid.szTip = Trunc(tooltip, 127);
        _added = Win32.Shell_NotifyIconW(Win32.NIM_ADD, ref nid);
        _lastTip = tooltip;
    }

    public void UpdateTooltip(string tooltip)
    {
        if (!_added || tooltip == _lastTip) return;
        var nid = MakeData();
        nid.uFlags = Win32.NIF_TIP;
        nid.szTip = Trunc(tooltip, 127);
        Win32.Shell_NotifyIconW(Win32.NIM_MODIFY, ref nid);
        _lastTip = tooltip;
    }

    public void Notify(string title, string message)
    {
        if (!_added) return;
        var nid = MakeData();
        nid.uFlags = Win32.NIF_INFO;
        nid.szInfoTitle = Trunc(title, 63);
        nid.szInfo = Trunc(message, 255);
        nid.dwInfoFlags = Win32.NIIF_INFO;
        Win32.Shell_NotifyIconW(Win32.NIM_MODIFY, ref nid);
    }

    public TrayAction ShowMenu(DaemonSnapshot snap, AppConfig cfg)
    {
        var menu = Win32.CreatePopupMenu();
        var tbSub = Win32.CreatePopupMenu();
        var pauseSub = Win32.CreatePopupMenu();
        var brSub = Win32.CreatePopupMenu();
        try
        {
            Win32.AppendMenuW(menu, Win32.MF_STRING, (nuint)TrayAction.OpenSettings, L.T("Open settings\tCtrl+Alt+S", "Otevřít nastavení\tCtrl+Alt+S"));

            var ddcMons = snap.Monitors.Where(m => m.DdcSupported).ToList();
            if (ddcMons.Count > 0)
            {
                var targetMon = cfg.TargetMonitors.Count > 0
                    ? ddcMons.FirstOrDefault(m => cfg.TargetMonitors.Contains(m.Device, StringComparer.OrdinalIgnoreCase)) ?? ddcMons[0]
                    : ddcMons[0];
                int? curBr = targetMon.Brightness;
                int step = Math.Clamp(cfg.Ddc.StepPercent, 1, 50);
                string upHk = string.IsNullOrWhiteSpace(cfg.Hotkeys.BrightnessUp) ? "" : $"\t{cfg.Hotkeys.BrightnessUp}";
                string dnHk = string.IsNullOrWhiteSpace(cfg.Hotkeys.BrightnessDown) ? "" : $"\t{cfg.Hotkeys.BrightnessDown}";
                Win32.AppendMenuW(brSub, Win32.MF_STRING, (nuint)TrayAction.BrightnessUp, L.T($"Increase +{step} %{upHk}", $"Zvýšit o +{step} %{upHk}"));
                Win32.AppendMenuW(brSub, Win32.MF_STRING, (nuint)TrayAction.BrightnessDown, L.T($"Decrease −{step} %{dnHk}", $"Snížit o −{step} %{dnHk}"));
                Win32.AppendMenuW(brSub, Win32.MF_SEPARATOR, 0, null);
                for (int p = 100; p >= 0; p -= 10)
                {
                    bool isCur = curBr.HasValue && Math.Abs(curBr.Value - p) <= 2;
                    Win32.AppendMenuW(brSub, Checked(isCur), (nuint)((int)TrayAction.BrightnessPresetBase + p), $"{p} %");
                }
                string brTitle = curBr.HasValue
                    ? L.T($"Monitor brightness ({curBr.Value} %)", $"Jas monitoru ({curBr.Value} %)")
                    : L.T("Monitor brightness", "Jas monitoru");
                Win32.AppendMenuW(menu, Win32.MF_POPUP, (nuint)brSub, brTitle);
            }
            else
            {
                Win32.AppendMenuW(menu, Win32.MF_STRING | Win32.MF_GRAYED, 0, L.T("Monitor brightness (DDC/CI unavailable)", "Jas monitoru (DDC/CI nedostupné)"));
            }

            Win32.AppendMenuW(menu, Win32.MF_SEPARATOR, 0, null);
            Win32.AppendMenuW(menu, Checked(snap.Blackout), (nuint)TrayAction.ToggleBlackout, L.T("Blackout OLED now\tCtrl+Alt+B", "Blackout OLED nyní\tCtrl+Alt+B"));
            Win32.AppendMenuW(menu, Checked(snap.IconsHidden), (nuint)TrayAction.ToggleIcons, L.T("Hide desktop icons\tCtrl+Alt+I", "Skrýt ikony na ploše\tCtrl+Alt+I"));

            Win32.AppendMenuW(tbSub, Checked(cfg.Taskbar.Mode == "off"), (nuint)TrayAction.TaskbarOff, L.T("Off (Windows default)", "Vypnuto (výchozí Windows)"));
            Win32.AppendMenuW(tbSub, Checked(cfg.Taskbar.Mode == "native"), (nuint)TrayAction.TaskbarNative, L.T("Native auto-hide", "Nativní auto-hide"));
            Win32.AppendMenuW(tbSub, Checked(cfg.Taskbar.Mode == "aggressive"), (nuint)TrayAction.TaskbarAggressive, L.T("Aggressive hide (no sliver)", "Agresivní skrytí (bez linky)"));
            Win32.AppendMenuW(menu, Win32.MF_POPUP, (nuint)tbSub, L.T("Taskbar", "Hlavní panel (taskbar)"));

            Win32.AppendMenuW(menu, Checked(cfg.FocusDim.Enabled), (nuint)TrayAction.ToggleFocusDim, L.T("Focus Dimmer\tCtrl+Alt+D", "Focus Dimmer\tCtrl+Alt+D"));
            Win32.AppendMenuW(menu, Checked(cfg.Zones.Enabled), (nuint)TrayAction.ToggleZones, L.T("Dim zones\tCtrl+Alt+Z", "Ztmavovací zóny\tCtrl+Alt+Z"));
            Win32.AppendMenuW(menu, Win32.MF_STRING, (nuint)TrayAction.PickZone, L.T("Add zone by dragging on screen…", "Přidat zónu výběrem na obrazovce…"));
            Win32.AppendMenuW(menu, Checked(cfg.Wallpaper.BlackEnabled), (nuint)TrayAction.ToggleWallpaper, L.T("Pure black wallpaper", "Čistě černá tapeta"));

            Win32.AppendMenuW(menu, Win32.MF_SEPARATOR, 0, null);
            int sessMin = (int)(snap.SessionActiveS / 60);
            Win32.AppendMenuW(menu, Win32.MF_STRING | Win32.MF_GRAYED, 0, L.T($"Active session: {sessMin / 60}h {sessMin % 60:00}m", $"Aktivní relace: {sessMin / 60}h {sessMin % 60:00}m"));
            Win32.AppendMenuW(menu, Win32.MF_STRING, (nuint)TrayAction.ResetSession, L.T("Reset Pixel Refresh timer", "Vynulovat časovač Pixel Refresh"));

            if (snap.Paused)
            {
                Win32.AppendMenuW(menu, Checked(true), (nuint)TrayAction.Resume, L.T("Resume protection", "Pokračovat v ochraně"));
            }
            else
            {
                Win32.AppendMenuW(pauseSub, Win32.MF_STRING, (nuint)TrayAction.Pause15m, L.T("For 15 minutes", "Na 15 minut"));
                Win32.AppendMenuW(pauseSub, Win32.MF_STRING, (nuint)TrayAction.Pause60m, L.T("For 1 hour", "Na 1 hodinu"));
                Win32.AppendMenuW(menu, Win32.MF_POPUP, (nuint)pauseSub, L.T("Pause protection", "Pozastavit ochranu"));
            }

            Win32.AppendMenuW(menu, Win32.MF_SEPARATOR, 0, null);
            Win32.AppendMenuW(menu, Win32.MF_STRING, (nuint)TrayAction.PanicRestore, L.T("Restore all (Panic)\tCtrl+Alt+Shift+R", "Obnovit vše (Panic)\tCtrl+Alt+Shift+R"));
            Win32.AppendMenuW(menu, Win32.MF_STRING, (nuint)TrayAction.Exit, L.T("Exit and restore all", "Ukončit a obnovit vše"));

            var pt = Win32.GetCursorPos();
            Win32.SetForegroundWindow(_hwnd);
            int cmd = Win32.TrackPopupMenu(menu, Win32.TPM_RIGHTBUTTON | Win32.TPM_RETURNCMD | Win32.TPM_NONOTIFY, pt.X, pt.Y, 0, _hwnd, 0);
            Win32.PostMessageW(_hwnd, 0, 0, 0);
            if (cmd >= (int)TrayAction.BrightnessPresetBase && cmd <= (int)TrayAction.BrightnessPresetBase + 100)
                return (TrayAction)cmd;
            return Enum.IsDefined(typeof(TrayAction), cmd) ? (TrayAction)cmd : TrayAction.None;
        }
        finally
        {
            Win32.DestroyMenu(brSub);
            Win32.DestroyMenu(tbSub);
            Win32.DestroyMenu(pauseSub);
            Win32.DestroyMenu(menu);
        }
    }

    private static uint Checked(bool on) => Win32.MF_STRING | (on ? Win32.MF_CHECKED : 0);
    private static string Trunc(string s, int max) => s.Length <= max ? s : s[..max];

    public void Remove()
    {
        if (_added)
        {
            var nid = MakeData();
            Win32.Shell_NotifyIconW(Win32.NIM_DELETE, ref nid);
            _added = false;
        }
    }

    public void Dispose()
    {
        Remove();
        if (_hIcon != 0)
        {
            Win32.DestroyIcon(_hIcon);
            _hIcon = 0;
        }
    }
}
