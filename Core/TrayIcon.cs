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

    public void Add(string tooltip = "OLED Care — Aktivní")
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
        try
        {
            Win32.AppendMenuW(menu, Win32.MF_STRING, (nuint)TrayAction.OpenSettings, "Otevřít nastavení\tCtrl+Alt+S");
            Win32.AppendMenuW(menu, Win32.MF_SEPARATOR, 0, null);
            Win32.AppendMenuW(menu, Checked(snap.Blackout), (nuint)TrayAction.ToggleBlackout, "Blackout OLED nyní\tCtrl+Alt+B");
            Win32.AppendMenuW(menu, Checked(snap.IconsHidden), (nuint)TrayAction.ToggleIcons, "Skrýt ikony na ploše\tCtrl+Alt+I");

            Win32.AppendMenuW(tbSub, Checked(cfg.Taskbar.Mode == "off"), (nuint)TrayAction.TaskbarOff, "Vypnuto (výchozí Windows)");
            Win32.AppendMenuW(tbSub, Checked(cfg.Taskbar.Mode == "native"), (nuint)TrayAction.TaskbarNative, "Nativní auto-hide");
            Win32.AppendMenuW(tbSub, Checked(cfg.Taskbar.Mode == "aggressive"), (nuint)TrayAction.TaskbarAggressive, "Agresivní skrytí (bez linky)");
            Win32.AppendMenuW(menu, Win32.MF_POPUP, (nuint)tbSub, "Hlavní panel (taskbar)");

            Win32.AppendMenuW(menu, Checked(cfg.FocusDim.Enabled), (nuint)TrayAction.ToggleFocusDim, "Focus Dimmer\tCtrl+Alt+D");
            Win32.AppendMenuW(menu, Checked(cfg.Zones.Enabled), (nuint)TrayAction.ToggleZones, "Ztmavovací zóny\tCtrl+Alt+Z");
            Win32.AppendMenuW(menu, Win32.MF_STRING, (nuint)TrayAction.PickZone, "Přidat zónu výběrem na obrazovce…");
            Win32.AppendMenuW(menu, Checked(cfg.Wallpaper.BlackEnabled), (nuint)TrayAction.ToggleWallpaper, "Čistě černá tapeta");

            Win32.AppendMenuW(menu, Win32.MF_SEPARATOR, 0, null);
            int sessMin = (int)(snap.SessionActiveS / 60);
            Win32.AppendMenuW(menu, Win32.MF_STRING | Win32.MF_GRAYED, 0, $"Aktivní relace: {sessMin / 60}h {sessMin % 60:00}m");
            Win32.AppendMenuW(menu, Win32.MF_STRING, (nuint)TrayAction.ResetSession, "Vynulovat časovač Pixel Refresh");

            if (snap.Paused)
            {
                Win32.AppendMenuW(menu, Checked(true), (nuint)TrayAction.Resume, "Pokračovat v ochraně");
            }
            else
            {
                Win32.AppendMenuW(pauseSub, Win32.MF_STRING, (nuint)TrayAction.Pause15m, "Na 15 minut");
                Win32.AppendMenuW(pauseSub, Win32.MF_STRING, (nuint)TrayAction.Pause60m, "Na 1 hodinu");
                Win32.AppendMenuW(menu, Win32.MF_POPUP, (nuint)pauseSub, "Pozastavit ochranu");
            }

            Win32.AppendMenuW(menu, Win32.MF_SEPARATOR, 0, null);
            Win32.AppendMenuW(menu, Win32.MF_STRING, (nuint)TrayAction.PanicRestore, "Obnovit vše (Panic)\tCtrl+Alt+Shift+R");
            Win32.AppendMenuW(menu, Win32.MF_STRING, (nuint)TrayAction.Exit, "Ukončit a obnovit vše");

            var pt = Win32.GetCursorPos();
            Win32.SetForegroundWindow(_hwnd);
            int cmd = Win32.TrackPopupMenu(menu, Win32.TPM_RIGHTBUTTON | Win32.TPM_RETURNCMD | Win32.TPM_NONOTIFY, pt.X, pt.Y, 0, _hwnd, 0);
            Win32.PostMessageW(_hwnd, 0, 0, 0);
            return Enum.IsDefined(typeof(TrayAction), cmd) ? (TrayAction)cmd : TrayAction.None;
        }
        finally
        {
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
