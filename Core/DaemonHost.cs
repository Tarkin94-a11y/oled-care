using System.Diagnostics;
using System.Runtime.InteropServices;
using OledCare.Native;

namespace OledCare.Core;

public sealed class DaemonHost : IDisposable
{
    private const nuint TimerFastId = 1;
    private const uint FastIntervalMs = 250;
    private const uint SlowIntervalMs = 1000;

    public AppConfig Config { get; private set; }
    public event Action? StateChanged;
    public event Action? OpenSettingsRequested;
    public event Action? PickZoneRequested;
    public event Action? ExitRequested;

    private readonly RecoveryService _recovery;
    private readonly TaskbarController _taskbar;
    private readonly HygieneTracker _hygiene;
    private readonly OverlayManager _overlays;
    private readonly HotkeyManager _hotkeys;
    private readonly TrayIcon _tray;
    private readonly Win32.WndProc _wndProc;
    private readonly uint _taskbarCreatedMsg;

    private nint _hwnd;
    private List<MonitorInfo> _monitors;
    private HashSet<string>? _targetDeviceCache;
    private List<MonitorInfo> _targetMonitorCache = new();
    private uint _activeTimerMs;
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    private bool _manualBlackout;
    private bool _blackoutActive;
    private Win32.POINT _blackoutCursor;
    private uint _blackoutLastTick;
    private double _blackoutEnteredS;
    private bool _idleDimActive;
    private bool _iconsHiddenByUs;
    private bool _ddcDropped;
    private double _pausedUntilS;
    private double _suspendAtS;
    private double _lastTickS;
    private int _statusDivider;
    private bool _disposed;

    public DaemonHost()
    {
        Config = AppConfig.Load();
        L.Current = Config.Language;
        _recovery = new RecoveryService();
        if (_recovery.IsDirty)
        {
            Storage.Log("INFO", "Dirty previous session detected — restoring saved OS state.");
            RecoveryService.RestoreFromDisk();
            _recovery = new RecoveryService();
        }

        _monitors = MonitorService.EnumerateMonitors(includeDdc: true);
        _taskbar = new TaskbarController(_recovery);
        _hygiene = new HygieneTracker();
        _overlays = new OverlayManager();
        _taskbarCreatedMsg = Win32.RegisterWindowMessageW("TaskbarCreated");

        _wndProc = WndProc;
        CreateMessageWindow();

        _hotkeys = new HotkeyManager(_hwnd);
        _tray = new TrayIcon(_hwnd);
        _tray.Add();

        var origIcons = DesktopIcons.GetVisible();
        if (origIcons.HasValue) _recovery.RecordOnce("desktop_icons_visible", origIcons.Value);
        _taskbar.BackupOriginalState();

        RebuildTargetCaches();
        ApplyConfigSideEffects();
        _lastTickS = NowS();
        UpdateTimerInterval();

        var names = string.Join(", ", _monitors.Take(2).Select(m => m.FriendlyName));
        _tray.Notify(L.T("OLED Care started", "OLED Care spuštěn"), L.T($"Protection active ({names}). Right-click the tray icon for menu.", $"Ochrana aktivní ({names}). Pravým klikem otevřeš menu."));
        TrimWorkingSet();
    }

    public void RunMessageLoop()
    {
        while (Win32.GetMessageW(out var msg, 0, 0, 0) > 0)
        {
            Win32.TranslateMessage(ref msg);
            Win32.DispatchMessageW(ref msg);
        }
    }

    public static void TrimWorkingSet()
    {
        try
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            GC.WaitForPendingFinalizers();
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            Win32.SetProcessWorkingSetSize(Win32.GetCurrentProcess(), -1, -1);
        }
        catch { }
    }

    private void RebuildTargetCaches()
    {
        _targetDeviceCache = Config.TargetMonitors.Count > 0
            ? Config.TargetMonitors.ToHashSet(StringComparer.OrdinalIgnoreCase)
            : null;
        _targetMonitorCache = MonitorService.FilterTargets(_monitors, Config.TargetMonitors);
    }

    private void UpdateTimerInterval()
    {
        bool needFast = Config.Enabled && !IsPaused()
            && (Config.Taskbar.Mode == "aggressive" || _blackoutActive || Config.FocusDim.Enabled || _overlays.IsOsdVisible);
        uint want = needFast ? FastIntervalMs : SlowIntervalMs;
        if (want != _activeTimerMs && _hwnd != 0)
        {
            Win32.SetTimer(_hwnd, TimerFastId, want, 0);
            _activeTimerMs = want;
        }
    }

    public nint Hwnd => _hwnd;
    private double NowS() => _clock.Elapsed.TotalSeconds;
    private bool IsPaused() => _pausedUntilS > NowS();
    private HashSet<string>? TargetDeviceSet() => _targetDeviceCache;
    private List<MonitorInfo> TargetMonitors() => _targetMonitorCache;

    private void CreateMessageWindow()
    {
        var wc = new Win32.WNDCLASSEXW
        {
            cbSize = (uint)Marshal.SizeOf<Win32.WNDCLASSEXW>(),
            lpfnWndProc = _wndProc,
            hInstance = Win32.GetModuleHandleW(null),
            lpszClassName = Storage.DaemonWindowClass,
        };
        Win32.RegisterClassExW(ref wc);
        _hwnd = Win32.CreateWindowExW(
            0, Storage.DaemonWindowClass, Storage.DaemonWindowTitle, Win32.WS_POPUP,
            0, 0, 0, 0, 0, 0, wc.hInstance, 0);
        if (_hwnd == 0) throw new InvalidOperationException("Failed to create hidden daemon message window.");
    }

    public DaemonSnapshot GetSnapshot()
    {
        var today = _hygiene.Today;
        double limit = Math.Max(60.0, Config.Hygiene.ReminderMinutes * 60.0);
        return new DaemonSnapshot
        {
            Enabled = Config.Enabled,
            Paused = IsPaused(),
            Blackout = _blackoutActive,
            IdleDim = _idleDimActive,
            IconsHidden = _iconsHiddenByUs,
            TaskbarMode = Config.Taskbar.Mode,
            FocusDimEnabled = Config.FocusDim.Enabled,
            ZonesEnabled = Config.Zones.Enabled,
            ZonesCount = Config.Zones.Items.Count,
            BlackWallpaper = Config.Wallpaper.BlackEnabled,
            IdleSeconds = Win32.GetIdleSeconds(),
            SessionActiveS = _hygiene.SessionActiveS,
            ReminderLimitS = limit,
            SessionProgress = Math.Clamp(_hygiene.SessionActiveS / limit, 0.0, 1.0),
            TodayActiveS = today.ActiveS,
            TodayProtectedS = today.ProtectedS,
            TodayBlackouts = today.Blackouts,
            RefreshSessions = _hygiene.RefreshSessions,
            Monitors = _monitors.ToList(),
            RegisteredHotkeys = new(_hotkeys.Registered),
            HotkeyErrors = new(_hotkeys.Errors),
        };
    }

    public void SaveAndApplyConfig()
    {
        Config.Save();
        ApplyConfigSideEffects();
    }

    public void AddZone(DimZone zone)
    {
        Config.Zones.Items.Add(zone);
        Config.Zones.Enabled = true;
        SaveAndApplyConfig();
        _tray.Notify("OLED Care", L.T($"Added dim zone ({zone.W}×{zone.H} px).", $"Přidána ztmavovací zóna ({zone.W}×{zone.H} px)."));
    }

    public bool SetMonitorBrightness(int index, int percent)
    {
        if (index < 0 || index >= _monitors.Count) return false;
        var mon = _monitors[index];
        int pct = Math.Clamp(percent, 0, 100);
        bool ok = DdcService.SetBrightness(mon.HMonitor, pct);
        if (ok)
        {
            mon.Brightness = pct;
            _overlays.ShowBrightnessOsd(mon, pct, NowS());
            UpdateTimerInterval();
            UpdateTooltip();
            RaiseChanged();
        }
        return ok;
    }

    public void AdjustTargetBrightness(int delta)
    {
        var targets = TargetMonitors();
        MonitorInfo? lastShown = null;
        int lastVal = 0;
        foreach (var mon in targets)
        {
            if (!mon.DdcSupported) continue;
            if (!mon.Brightness.HasValue)
            {
                var read = DdcService.GetBrightness(mon.HMonitor);
                mon.DdcSupported = read.Supported;
                mon.Brightness = read.Current;
            }
            if (!mon.Brightness.HasValue) continue;
            int next = Math.Clamp(mon.Brightness.Value + delta, 0, 100);
            if (DdcService.SetBrightness(mon.HMonitor, next))
            {
                mon.Brightness = next;
                lastShown = mon;
                lastVal = next;
            }
        }
        if (lastShown is not null)
        {
            _overlays.ShowBrightnessOsd(lastShown, lastVal, NowS());
            UpdateTimerInterval();
        }
        else
        {
            _tray.Notify(L.T("OLED Care — Brightness", "OLED Care — Jas"), L.T("No target monitor supports DDC/CI.", "Žádný cílový monitor nepodporuje DDC/CI."));
        }
    }

    public void SetTargetBrightness(int percent)
    {
        int pct = Math.Clamp(percent, 0, 100);
        MonitorInfo? lastShown = null;
        foreach (var mon in TargetMonitors())
        {
            if (!mon.DdcSupported) continue;
            if (DdcService.SetBrightness(mon.HMonitor, pct))
            {
                mon.Brightness = pct;
                lastShown = mon;
            }
        }
        if (lastShown is not null)
        {
            _overlays.ShowBrightnessOsd(lastShown, pct, NowS());
            UpdateTimerInterval();
        }
    }

    public void RefreshMonitors()
    {
        _monitors = MonitorService.EnumerateMonitors(includeDdc: true);
        RebuildTargetCaches();
        _taskbar.RefreshHandles(NowS());
        WriteStatusFile();
        RaiseChanged();
    }

    public void ApplyConfigSideEffects()
    {
        L.Current = Config.Language;
        RebuildTargetCaches();
        if (!Config.Enabled || IsPaused())
        {
            _taskbar.ApplyMode("off", null, NowS());
            if (_iconsHiddenByUs) SetIconsHidden(false);
            WallpaperService.Restore(_recovery);
            _overlays.HideAll();
            RestoreDdcIfDropped();
            UpdateTimerInterval();
            UpdateTooltip();
            WriteStatusFile();
            RaiseChanged();
            return;
        }

        _taskbar.ApplyMode(Config.Taskbar.Mode, TargetDeviceSet(), NowS());

        if (Config.Wallpaper.BlackEnabled) WallpaperService.EnableBlack(_recovery);
        else WallpaperService.Restore(_recovery);

        if (Config.DesktopIcons.Mode == "always" || Config.DesktopIcons.HiddenManual)
            SetIconsHidden(true);
        else if (Config.DesktopIcons.Mode == "off")
            if (_iconsHiddenByUs) SetIconsHidden(false);

        _hotkeys.RegisterMap(Config.Hotkeys.AsDictionary());
        UpdateTimerInterval();
        UpdateTooltip();
        WriteStatusFile();
        RaiseChanged();
    }

    public void WriteStatusFile()
    {
        try
        {
            Storage.AtomicWriteJson(Storage.StatusPath, GetSnapshot());
        }
        catch { }
    }

    public void ExecuteAction(TrayAction action)
    {
        switch (action)
        {
            case TrayAction.OpenSettings:
                OpenSettingsRequested?.Invoke();
                return;
            case TrayAction.PickZone:
                PickZoneRequested?.Invoke();
                return;
            case TrayAction.ToggleBlackout:
                if (_blackoutActive) ExitBlackout();
                else EnterBlackout(manual: true);
                break;
            case TrayAction.ToggleIcons:
                bool hide = !_iconsHiddenByUs;
                Config.DesktopIcons.HiddenManual = hide;
                if (!hide && Config.DesktopIcons.Mode == "always") Config.DesktopIcons.Mode = "off";
                SetIconsHidden(hide);
                Config.Save();
                break;
            case TrayAction.TaskbarOff:
                SetTaskbarMode("off");
                break;
            case TrayAction.TaskbarNative:
                SetTaskbarMode("native");
                break;
            case TrayAction.TaskbarAggressive:
                SetTaskbarMode("aggressive");
                break;
            case TrayAction.ToggleFocusDim:
                Config.FocusDim.Enabled = !Config.FocusDim.Enabled;
                Config.Save();
                break;
            case TrayAction.ToggleZones:
                Config.Zones.Enabled = !Config.Zones.Enabled;
                Config.Save();
                break;
            case TrayAction.ToggleWallpaper:
                Config.Wallpaper.BlackEnabled = !Config.Wallpaper.BlackEnabled;
                Config.Save();
                if (Config.Wallpaper.BlackEnabled) WallpaperService.EnableBlack(_recovery);
                else WallpaperService.Restore(_recovery);
                break;
            case TrayAction.ResetSession:
                _hygiene.ResetSession(countRefresh: true);
                _tray.Notify("OLED Care", L.T("Pixel Refresh timer reset.", "Časovač Pixel Refresh byl vynulován."));
                break;
            case TrayAction.Pause15m:
                _pausedUntilS = NowS() + 15 * 60;
                ApplyConfigSideEffects();
                _tray.Notify("OLED Care", L.T("Protection paused for 15 minutes.", "Ochrana pozastavena na 15 minut."));
                break;
            case TrayAction.Pause60m:
                _pausedUntilS = NowS() + 60 * 60;
                ApplyConfigSideEffects();
                _tray.Notify("OLED Care", L.T("Protection paused for 1 hour.", "Ochrana pozastavena na 1 hodinu."));
                break;
            case TrayAction.Resume:
                _pausedUntilS = 0;
                ApplyConfigSideEffects();
                break;
            case TrayAction.PanicRestore:
                PanicRestore();
                break;
            case TrayAction.BrightnessUp:
                AdjustTargetBrightness(Math.Clamp(Config.Ddc.StepPercent, 1, 50));
                break;
            case TrayAction.BrightnessDown:
                AdjustTargetBrightness(-Math.Clamp(Config.Ddc.StepPercent, 1, 50));
                break;
            case TrayAction.Exit:
                ExitRequested?.Invoke();
                return;
            default:
                int raw = (int)action;
                if (raw >= (int)TrayAction.BrightnessPresetBase && raw <= (int)TrayAction.BrightnessPresetBase + 100)
                    SetTargetBrightness(raw - (int)TrayAction.BrightnessPresetBase);
                break;
        }
        UpdateTimerInterval();
        UpdateTooltip();
        WriteStatusFile();
        RaiseChanged();
    }

    private void SetTaskbarMode(string mode)
    {
        Config.Taskbar.Mode = mode;
        Config.Save();
        _taskbar.ApplyMode(mode, TargetDeviceSet(), NowS());
    }

    private void CycleTaskbar()
    {
        string next = Config.Taskbar.Mode switch
        {
            "off" => "native",
            "native" => "aggressive",
            _ => "off",
        };
        SetTaskbarMode(next);
        var label = next switch
        {
            "off" => L.T("Off", "Vypnuto"),
            "native" => L.T("Native auto-hide", "Nativní auto-hide"),
            _ => L.T("Aggressive hide", "Agresivní skrytí"),
        };
        _tray.Notify(L.T("Taskbar", "Hlavní panel"), L.T($"Mode: {label}", $"Režim: {label}"));
        RaiseChanged();
    }

    public void PanicRestore()
    {
        ExitBlackout();
        _idleDimActive = false;
        _pausedUntilS = 0;
        Config.DesktopIcons.Mode = "off";
        Config.DesktopIcons.HiddenManual = false;
        Config.Taskbar.Mode = "off";
        Config.FocusDim.Enabled = false;
        Config.Zones.Enabled = false;
        Config.Wallpaper.BlackEnabled = false;
        Config.Save();

        _overlays.HideAll();
        _taskbar.Restore();
        SetIconsHidden(false);
        DesktopIcons.SetVisible(true);
        WallpaperService.Restore(_recovery);
        RestoreDdcIfDropped();
        _tray.Notify(L.T("OLED Care — Restored", "OLED Care — Obnoveno"), L.T("All Windows elements have been restored to default.", "Všechny prvky Windows byly vráceny do výchozího stavu."));
        UpdateTooltip();
        RaiseChanged();
    }

    private void SetIconsHidden(bool hide)
    {
        if (hide)
        {
            if (!_iconsHiddenByUs)
            {
                var cur = DesktopIcons.GetVisible();
                if (cur.HasValue) _recovery.RecordOnce("desktop_icons_visible", cur.Value);
            }
            DesktopIcons.SetVisible(false);
            _iconsHiddenByUs = true;
        }
        else
        {
            DesktopIcons.SetVisible(_recovery.State.DesktopIconsVisible ?? true);
            _iconsHiddenByUs = false;
        }
    }

    private void EnterBlackout(bool manual)
    {
        _manualBlackout = manual;
        if (!_blackoutActive)
        {
            _blackoutActive = true;
            _blackoutCursor = Win32.GetCursorPos();
            _blackoutLastTick = Win32.GetLastInputTick();
            _blackoutEnteredS = NowS();
            DropDdcIfEnabled();
        }
    }

    private void ExitBlackout()
    {
        _manualBlackout = false;
        if (_blackoutActive)
        {
            _blackoutActive = false;
            RestoreDdcIfDropped();
        }
    }

    private bool CheckBlackoutWake(double now)
    {
        if (!_blackoutActive) return false;
        if (now - _blackoutEnteredS < 0.35)
        {
            _blackoutCursor = Win32.GetCursorPos();
            _blackoutLastTick = Win32.GetLastInputTick();
            return false;
        }
        uint curTick = Win32.GetLastInputTick();
        var curPos = Win32.GetCursorPos();
        if (curTick == _blackoutLastTick) return false;

        int dx = curPos.X - _blackoutCursor.X;
        int dy = curPos.Y - _blackoutCursor.Y;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist >= Config.IdleDim.WakeDeadzonePx) return true;
        if (dx == 0 && dy == 0) return true; // keyboard or mouse click

        _blackoutLastTick = curTick; // ignore optical micro-jitter
        return false;
    }

    private void DropDdcIfEnabled()
    {
        if (!Config.Ddc.IdleDropEnabled || _ddcDropped) return;
        bool changed = false;
        foreach (var m in TargetMonitors())
        {
            if (m.DdcSupported)
            {
                if (m.Brightness.HasValue) _recovery.RecordBrightnessOnce(m.Device, m.Brightness.Value);
                if (DdcService.SetBrightness(m.HMonitor, Config.Ddc.IdleBrightness)) changed = true;
            }
        }
        if (changed) _ddcDropped = true;
    }

    private void RestoreDdcIfDropped()
    {
        if (!_ddcDropped) return;
        foreach (var m in TargetMonitors())
        {
            int? target = Config.Ddc.ActiveBrightness;
            if (!target.HasValue && _recovery.State.OriginalBrightness.TryGetValue(m.Device, out int orig))
                target = orig;
            if (target.HasValue) DdcService.SetBrightness(m.HMonitor, target.Value);
        }
        _ddcDropped = false;
    }

    private void OnTick()
    {
        double now = NowS();
        double dt = Math.Clamp(now - _lastTickS, 0.0, 5.0);
        _lastTickS = now;

        bool locked = Win32.IsWorkstationLocked();
        _overlays.UpdateOsd(now);
        bool paused = IsPaused();
        if (!Config.Enabled || paused)
        {
            ExitBlackout();
            _idleDimActive = false;
            _overlays.HideAll();
            _taskbar.Update(now, Win32.GetCursorPos(), _monitors, null, Config.Taskbar, false, paused: true);
            UpdateTimerInterval();
            return;
        }

        var targets = TargetMonitors();
        var own = _overlays.OwnedHwnds();
        own.Add(_hwnd);
        var fg = _overlays.InspectForeground(_monitors, own);
        double idleS = Win32.GetIdleSeconds();
        var cursor = Win32.GetCursorPos();

        if (_blackoutActive && !locked && CheckBlackoutWake(now))
            ExitBlackout();

        var idm = Config.IdleDim;
        bool ignoreFs = idm.IgnoreFullscreen && fg.Fullscreen;
        bool appExcl = idm.ExcludedApps.Contains(fg.Exe);
        bool autoBo = false, autoDim = false;
        if (idm.Enabled && !locked && !ignoreFs && !appExcl)
        {
            if (idm.BlackoutAfterSeconds > 0 && idleS >= idm.BlackoutAfterSeconds) autoBo = true;
            else if (idm.DimAfterSeconds > 0 && idleS >= idm.DimAfterSeconds) autoDim = true;
        }

        if (autoBo && !_blackoutActive) EnterBlackout(manual: false);
        else if (!_manualBlackout && !autoBo && _blackoutActive) ExitBlackout();

        _idleDimActive = autoDim && !_blackoutActive;
        if (_idleDimActive) DropDdcIfEnabled();
        else if (!_blackoutActive && _ddcDropped) RestoreDdcIfDropped();

        var di = Config.DesktopIcons;
        if (di.Mode == "always" || di.HiddenManual)
        {
            if (!_iconsHiddenByUs) SetIconsHidden(true);
        }
        else if (di.Mode == "idle")
        {
            if (idleS >= di.IdleSeconds || _blackoutActive)
            {
                if (!_iconsHiddenByUs) SetIconsHidden(true);
            }
            else if (_iconsHiddenByUs && idleS < 2.0)
            {
                SetIconsHidden(false);
            }
        }

        _taskbar.Update(now, cursor, _monitors, TargetDeviceSet(), Config.Taskbar, _blackoutActive, paused: false);

        double dimAlpha = _blackoutActive ? 1.0 : (_idleDimActive ? idm.DimOpacity : 0.0);
        _overlays.UpdateIdle(now, targets, dimAlpha, _blackoutActive, idm.ShowClockOnBlackout, idm.ClockColorLevel, idm.ClockShiftSeconds);

        _overlays.UpdateFocus(
            Config.FocusDim.Enabled, Config.FocusDim.Opacity, targets, fg,
            Config.FocusDim.DisableInFullscreen, Config.FocusDim.ExcludedApps,
            suppress: _blackoutActive || _idleDimActive || locked,
            ownHwnds: own);

        bool hideZones = Config.Zones.HideInFullscreen && fg.Fullscreen;
        _overlays.UpdateZones(Config.Zones.Enabled, Config.Zones.Items, suppress: _blackoutActive || locked || hideZones);

        bool remind = _hygiene.Tick(dt, _blackoutActive, _idleDimActive, locked, Config.Hygiene);
        if (remind)
        {
            int mins = Config.Hygiene.ReminderMinutes;
            _tray.Notify(L.T("OLED Care — Time for Pixel Refresh", "OLED Care — Čas na Pixel Refresh"), L.T($"Display has been active continuously for {mins / 60} h {mins % 60:00} m. Consider a short break or panel maintenance.", $"Displej svítí nepřetržitě {mins / 60} h {mins % 60:00} m. Zvaž krátkou pauzu nebo údržbu panelu."));
        }

        if (++_statusDivider >= (_activeTimerMs <= FastIntervalMs ? 8 : 2))
        {
            _statusDivider = 0;
            UpdateTimerInterval();
            UpdateTooltip();
            if (Win32.FindWindowW(null, Storage.SettingsWindowTitle) != 0) WriteStatusFile();
            RaiseChanged();
        }
    }

    private void UpdateTooltip()
    {
        string state = IsPaused() ? L.T("Paused", "Pozastaveno")
            : _blackoutActive ? "Blackout"
            : _idleDimActive ? L.T("Dimmed", "Stmíváno")
            : Config.Enabled ? L.T("Active", "Aktivní") : L.T("Off", "Vypnuto");
        int sm = (int)(_hygiene.SessionActiveS / 60);
        var brMon = TargetMonitors().FirstOrDefault(m => m.DdcSupported && m.Brightness.HasValue);
        string brPart = brMon is not null ? L.T($" | Brightness {brMon.Brightness} %", $" | Jas {brMon.Brightness} %") : "";
        _tray.UpdateTooltip(L.T($"OLED Care — {state}{brPart} | Session {sm / 60}h {sm % 60:00}m", $"OLED Care — {state}{brPart} | Relace {sm / 60}h {sm % 60:00}m"));
    }

    private void RaiseChanged() => StateChanged?.Invoke();

    private nint WndProc(nint hwnd, uint msg, nuint wParam, nint lParam)
    {
        if (msg == Win32.WM_TIMER && wParam == TimerFastId)
        {
            OnTick();
            return 0;
        }
        if (msg == Win32.WM_HOTKEY)
        {
            var key = _hotkeys.Resolve((int)wParam);
            switch (key)
            {
                case "blackout": ExecuteAction(TrayAction.ToggleBlackout); break;
                case "toggle_icons": ExecuteAction(TrayAction.ToggleIcons); break;
                case "cycle_taskbar": CycleTaskbar(); break;
                case "toggle_focus_dim": ExecuteAction(TrayAction.ToggleFocusDim); break;
                case "toggle_zones": ExecuteAction(TrayAction.ToggleZones); break;
                case "brightness_up": ExecuteAction(TrayAction.BrightnessUp); break;
                case "brightness_down": ExecuteAction(TrayAction.BrightnessDown); break;
                case "open_settings": OpenSettingsRequested?.Invoke(); break;
                case "panic_restore": ExecuteAction(TrayAction.PanicRestore); break;
            }
            return 0;
        }
        if (msg == Win32.WM_TRAYICON)
        {
            int ev = (int)((long)lParam & 0xFFFF);
            if (ev == Win32.WM_LBUTTONDBLCLK)
            {
                OpenSettingsRequested?.Invoke();
            }
            else if (ev == Win32.WM_RBUTTONUP)
            {
                var action = _tray.ShowMenu(GetSnapshot(), Config);
                if (action != TrayAction.None) ExecuteAction(action);
            }
            return 0;
        }
        if (msg == Win32.WM_OPEN_SETTINGS)
        {
            OpenSettingsRequested?.Invoke();
            return 0;
        }
        if (msg == Win32.WM_RELOAD_CONFIG)
        {
            Config = AppConfig.Load();
            ApplyConfigSideEffects();
            return 0;
        }
        if (msg == Win32.WM_ACTION)
        {
            int code = (int)wParam;
            if ((code >= (int)TrayAction.BrightnessPresetBase && code <= (int)TrayAction.BrightnessPresetBase + 100)
                || Enum.IsDefined(typeof(TrayAction), code))
                ExecuteAction((TrayAction)code);
            return 0;
        }
        if (msg == Win32.WM_SET_BRIGHTNESS)
        {
            SetMonitorBrightness((int)wParam, (int)lParam);
            WriteStatusFile();
            return 0;
        }
        if (msg == Win32.WM_ZONE_PICKED)
        {
            try
            {
                if (File.Exists(Storage.PickedZonePath))
                {
                    var zone = Storage.LoadJson<DimZone>(Storage.PickedZonePath, () => new DimZone { W = 0, H = 0 });
                    File.Delete(Storage.PickedZonePath);
                    if (zone.W >= 4 && zone.H >= 4) AddZone(zone);
                }
            }
            catch { }
            return 0;
        }
        if (msg == Win32.WM_DESTROY)
        {
            Win32.PostQuitMessage(0);
            return 0;
        }
        if (msg == Win32.WM_DISPLAYCHANGE)
        {
            RefreshMonitors();
            return 0;
        }
        if (msg == Win32.WM_POWERBROADCAST)
        {
            if ((int)wParam == Win32.PBT_APMSUSPEND) _suspendAtS = NowS();
            else if ((int)wParam is Win32.PBT_APMRESUMEAUTOMATIC or Win32.PBT_APMRESUMESUSPEND)
            {
                if (_suspendAtS > 0)
                {
                    _hygiene.OnWakeFromSleep(NowS() - _suspendAtS, Config.Hygiene);
                    _suspendAtS = 0;
                }
                RefreshMonitors();
                ExitBlackout();
            }
            return 1;
        }
        if (_taskbarCreatedMsg != 0 && msg == _taskbarCreatedMsg)
        {
            _tray.Add();
            _taskbar.RefreshHandles(NowS());
            if (Config.Enabled && !IsPaused()) _taskbar.ApplyMode(Config.Taskbar.Mode, TargetDeviceSet(), NowS());
            return 0;
        }
        if (msg == Win32.WM_QUERYENDSESSION) return 1;
        if (msg is Win32.WM_ENDSESSION or Win32.WM_QUIT_RESTORE or Win32.WM_CLOSE)
        {
            ExitRequested?.Invoke();
            return 0;
        }
        return Win32.DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { if (_hwnd != 0) Win32.KillTimer(_hwnd, TimerFastId); } catch { }
        try { _hotkeys.UnregisterAll(); } catch { }
        try { _hygiene.Save(); } catch { }
        try { _overlays.Dispose(); } catch { }
        try { _taskbar.Restore(); } catch { }
        try { DesktopIcons.SetVisible(_recovery.State.DesktopIconsVisible ?? true); } catch { }
        try { WallpaperService.Restore(_recovery); } catch { }
        try
        {
            RestoreDdcIfDropped();
            foreach (var (dev, val) in _recovery.State.OriginalBrightness)
            {
                var mon = _monitors.FirstOrDefault(m => m.Device.Equals(dev, StringComparison.OrdinalIgnoreCase));
                if (mon is not null) DdcService.SetBrightness(mon.HMonitor, val);
            }
        }
        catch { }
        try { _recovery.ClearAll(); } catch { }
        try { _tray.Dispose(); } catch { }
        try { if (_hwnd != 0) { Win32.DestroyWindow(_hwnd); _hwnd = 0; } } catch { }
    }
}
