using System.Text.Json.Serialization;

namespace OledCare;

public sealed class AppConfig
{
    [JsonPropertyName("version")] public int Version { get; set; } = 1;
    [JsonPropertyName("language")] public string Language { get; set; } = "en";
    [JsonPropertyName("enabled")] public bool Enabled { get; set; } = true;
    [JsonPropertyName("target_monitors")] public List<string> TargetMonitors { get; set; } = new();
    [JsonPropertyName("desktop_icons")] public DesktopIconsConfig DesktopIcons { get; set; } = new();
    [JsonPropertyName("taskbar")] public TaskbarConfig Taskbar { get; set; } = new();
    [JsonPropertyName("wallpaper")] public WallpaperConfig Wallpaper { get; set; } = new();
    [JsonPropertyName("idle_dim")] public IdleDimConfig IdleDim { get; set; } = new();
    [JsonPropertyName("focus_dim")] public FocusDimConfig FocusDim { get; set; } = new();
    [JsonPropertyName("ddc")] public DdcConfig Ddc { get; set; } = new();
    [JsonPropertyName("zones")] public ZonesConfig Zones { get; set; } = new();
    [JsonPropertyName("hygiene")] public HygieneConfig Hygiene { get; set; } = new();
    [JsonPropertyName("hotkeys")] public HotkeysConfig Hotkeys { get; set; } = new();

    public AutomationOptions Automation { get; set; } = new();

    public static AppConfig Load()
    {
        if (!File.Exists(Storage.ConfigPath))
        {
            var fresh = new AppConfig();
            fresh.Normalize();
            fresh.Save();
            return fresh;
        }
        var cfg = Storage.LoadJson(Storage.ConfigPath, () => new AppConfig());
        cfg.Normalize();
        return cfg;
    }

    public void CopyFrom(AppConfig c)
    {
        Language = c.Language;
        Enabled = c.Enabled;
        TargetMonitors = c.TargetMonitors;
        DesktopIcons = c.DesktopIcons;
        Taskbar = c.Taskbar;
        Wallpaper = c.Wallpaper;
        IdleDim = c.IdleDim;
        FocusDim = c.FocusDim;
        Ddc = c.Ddc;
        Zones = c.Zones;
        Hygiene = c.Hygiene;
        Hotkeys = c.Hotkeys;
        Automation = c.Automation;
    }

    public void Save()
    {
        Normalize();
        Storage.AtomicWriteJson(Storage.ConfigPath, this);
    }

    public void Normalize()
    {
        Language = Core.L.Normalize(Language);
        TargetMonitors ??= new();
        DesktopIcons ??= new();
        Taskbar ??= new();
        Wallpaper ??= new();
        IdleDim ??= new();
        FocusDim ??= new();
        Ddc ??= new();
        Zones ??= new();
        Hygiene ??= new();
        Hotkeys ??= new();
        Automation ??= new();
        Automation.Normalize();

        if (DesktopIcons.Mode is not ("off" or "idle" or "always"))
            DesktopIcons.Mode = "idle";
        DesktopIcons.IdleSeconds = Math.Clamp(DesktopIcons.IdleSeconds, 5, 3600);

        if (Taskbar.Mode is not ("off" or "native" or "aggressive"))
            Taskbar.Mode = "aggressive";
        Taskbar.RevealDelayMs = Math.Clamp(Taskbar.RevealDelayMs, 0, 2000);
        Taskbar.HideDelayMs = Math.Clamp(Taskbar.HideDelayMs, 100, 5000);
        Taskbar.EdgeTriggerPx = Math.Clamp(Taskbar.EdgeTriggerPx, 1, 16);

        IdleDim.DimAfterSeconds = Math.Clamp(IdleDim.DimAfterSeconds, 0, 7200);
        IdleDim.DimOpacity = Math.Round(Math.Clamp(IdleDim.DimOpacity, 0.10, 0.98), 2);
        IdleDim.BlackoutAfterSeconds = Math.Clamp(IdleDim.BlackoutAfterSeconds, 0, 14400);
        IdleDim.ClockColorLevel = Math.Clamp(IdleDim.ClockColorLevel, 10, 90);
        IdleDim.ClockShiftSeconds = Math.Clamp(IdleDim.ClockShiftSeconds, 10, 300);
        IdleDim.WakeDeadzonePx = Math.Clamp(IdleDim.WakeDeadzonePx, 1, 120);
        IdleDim.ExcludedApps = CleanApps(IdleDim.ExcludedApps);

        FocusDim.Opacity = Math.Round(Math.Clamp(FocusDim.Opacity, 0.08, 0.92), 2);
        FocusDim.ExcludedApps = CleanApps(FocusDim.ExcludedApps);

        Ddc.IdleBrightness = Math.Clamp(Ddc.IdleBrightness, 0, 100);
        Ddc.StepPercent = Math.Clamp(Ddc.StepPercent, 1, 50);
        if (Ddc.ActiveBrightness.HasValue)
            Ddc.ActiveBrightness = Math.Clamp(Ddc.ActiveBrightness.Value, 0, 100);

        Zones.Items = (Zones.Items ?? new())
            .Where(z => z is { W: >= 4, H: >= 4 })
            .Select(z =>
            {
                z.Id = string.IsNullOrWhiteSpace(z.Id) ? Guid.NewGuid().ToString("N")[..8] : z.Id;
                z.Name = string.IsNullOrWhiteSpace(z.Name) ? Core.L.T("Zone", "Zóna") : z.Name.Trim();
                z.W = Math.Clamp(z.W, 4, 16384);
                z.H = Math.Clamp(z.H, 4, 16384);
                z.Opacity = Math.Round(Math.Clamp(z.Opacity, 0.05, 1.0), 2);
                return z;
            })
            .ToList();

        Hygiene.ReminderMinutes = Math.Clamp(Hygiene.ReminderMinutes, 15, 720);
        Hygiene.AutoResetBlackoutMinutes = Math.Clamp(Hygiene.AutoResetBlackoutMinutes, 1, 120);
        Hygiene.AutoResetSleepMinutes = Math.Clamp(Hygiene.AutoResetSleepMinutes, 1, 120);
    }

    private static List<string> CleanApps(List<string>? apps)
    {
        if (apps is null) return new();
        return apps
            .Select(a => (a ?? "").Trim().ToLowerInvariant())
            .Where(a => a.Length > 0)
            .Distinct()
            .ToList();
    }

    public static DimZone CreatePreset(string preset, MonitorInfo mon)
    {
        return preset switch
        {
            "browser_top" => new DimZone
            {
                Name = Core.L.T("Browser top bar", "Horní lišta prohlížeče"),
                MonitorDevice = mon.Device,
                X = mon.X, Y = mon.Y, W = mon.W,
                H = Math.Min(116, Math.Max(72, (int)(mon.H * 0.08))),
                Opacity = 0.72, Enabled = true,
            },
            "left_sidebar" => new DimZone
            {
                Name = Core.L.T("Left sidebar", "Levý boční panel"),
                MonitorDevice = mon.Device,
                X = mon.X, Y = mon.Y,
                W = Math.Min(300, Math.Max(180, (int)(mon.W * 0.12))),
                H = mon.H, Opacity = 0.65, Enabled = true,
            },
            "right_sidebar" => new DimZone
            {
                Name = Core.L.T("Right sidebar", "Pravý boční panel"),
                MonitorDevice = mon.Device,
                X = mon.X + mon.W - Math.Min(300, Math.Max(180, (int)(mon.W * 0.12))),
                Y = mon.Y,
                W = Math.Min(300, Math.Max(180, (int)(mon.W * 0.12))),
                H = mon.H, Opacity = 0.65, Enabled = true,
            },
            _ => new DimZone
            {
                Name = Core.L.T("Bottom strip", "Spodní pruh"),
                MonitorDevice = mon.Device,
                X = mon.X, Y = mon.Y + mon.H - 56, W = mon.W, H = 56,
                Opacity = 0.75, Enabled = true,
            },
        };
    }
}

public sealed class DesktopIconsConfig
{
    [JsonPropertyName("mode")] public string Mode { get; set; } = "idle";
    [JsonPropertyName("idle_seconds")] public int IdleSeconds { get; set; } = 30;
    [JsonPropertyName("hidden_manual")] public bool HiddenManual { get; set; }
}

public sealed class TaskbarConfig
{
    [JsonPropertyName("mode")] public string Mode { get; set; } = "aggressive";
    [JsonPropertyName("reveal_delay_ms")] public int RevealDelayMs { get; set; } = 140;
    [JsonPropertyName("hide_delay_ms")] public int HideDelayMs { get; set; } = 450;
    [JsonPropertyName("edge_trigger_px")] public int EdgeTriggerPx { get; set; } = 2;
}

public sealed class WallpaperConfig
{
    [JsonPropertyName("black_enabled")] public bool BlackEnabled { get; set; }
}

public sealed class IdleDimConfig
{
    [JsonPropertyName("enabled")] public bool Enabled { get; set; } = true;
    [JsonPropertyName("dim_after_seconds")] public int DimAfterSeconds { get; set; } = 120;
    [JsonPropertyName("dim_opacity")] public double DimOpacity { get; set; } = 0.62;
    [JsonPropertyName("blackout_after_seconds")] public int BlackoutAfterSeconds { get; set; } = 300;
    [JsonPropertyName("show_clock_on_blackout")] public bool ShowClockOnBlackout { get; set; } = true;
    [JsonPropertyName("clock_color_level")] public int ClockColorLevel { get; set; } = 28;
    [JsonPropertyName("clock_shift_seconds")] public int ClockShiftSeconds { get; set; } = 30;
    [JsonPropertyName("wake_deadzone_px")] public int WakeDeadzonePx { get; set; } = 8;
    [JsonPropertyName("ignore_fullscreen")] public bool IgnoreFullscreen { get; set; } = true;
    [JsonPropertyName("excluded_apps")] public List<string> ExcludedApps { get; set; } = new();
}

public sealed class FocusDimConfig
{
    [JsonPropertyName("enabled")] public bool Enabled { get; set; }
    [JsonPropertyName("opacity")] public double Opacity { get; set; } = 0.48;
    [JsonPropertyName("disable_in_fullscreen")] public bool DisableInFullscreen { get; set; } = true;
    [JsonPropertyName("excluded_apps")] public List<string> ExcludedApps { get; set; } = new()
    {
        "explorer.exe",
        "shellexperiencehost.exe",
        "startmenuexperiencehost.exe",
        "searchhost.exe",
        "textinputhost.exe",
        "oledcare.exe",
    };
}

public sealed class DdcConfig
{
    [JsonPropertyName("idle_drop_enabled")] public bool IdleDropEnabled { get; set; }
    [JsonPropertyName("idle_brightness")] public int IdleBrightness { get; set; } = 10;
    [JsonPropertyName("active_brightness")] public int? ActiveBrightness { get; set; }
    [JsonPropertyName("step_percent")] public int StepPercent { get; set; } = 10;
}

public sealed class ZonesConfig
{
    [JsonPropertyName("enabled")] public bool Enabled { get; set; } = true;
    [JsonPropertyName("hide_in_fullscreen")] public bool HideInFullscreen { get; set; } = true;
    [JsonPropertyName("items")] public List<DimZone> Items { get; set; } = new();
}

public sealed class DimZone
{
    [JsonPropertyName("id")] public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    [JsonPropertyName("name")] public string Name { get; set; } = "Zone";
    [JsonPropertyName("monitor_device")] public string MonitorDevice { get; set; } = "";
    [JsonPropertyName("x")] public int X { get; set; }
    [JsonPropertyName("y")] public int Y { get; set; }
    [JsonPropertyName("w")] public int W { get; set; }
    [JsonPropertyName("h")] public int H { get; set; }
    [JsonPropertyName("opacity")] public double Opacity { get; set; } = 0.72;
    [JsonPropertyName("enabled")] public bool Enabled { get; set; } = true;
}

public sealed class HygieneConfig
{
    [JsonPropertyName("enabled")] public bool Enabled { get; set; } = true;
    [JsonPropertyName("reminder_minutes")] public int ReminderMinutes { get; set; } = 240;
    [JsonPropertyName("auto_reset_blackout_minutes")] public int AutoResetBlackoutMinutes { get; set; } = 10;
    [JsonPropertyName("auto_reset_sleep_minutes")] public int AutoResetSleepMinutes { get; set; } = 10;
}

public sealed class HotkeysConfig
{
    [JsonPropertyName("blackout")] public string Blackout { get; set; } = "Ctrl+Alt+B";
    [JsonPropertyName("toggle_icons")] public string ToggleIcons { get; set; } = "Ctrl+Alt+I";
    [JsonPropertyName("cycle_taskbar")] public string CycleTaskbar { get; set; } = "Ctrl+Alt+T";
    [JsonPropertyName("toggle_focus_dim")] public string ToggleFocusDim { get; set; } = "Ctrl+Alt+D";
    [JsonPropertyName("toggle_zones")] public string ToggleZones { get; set; } = "Ctrl+Alt+Z";
    [JsonPropertyName("brightness_up")] public string BrightnessUp { get; set; } = "Ctrl+Alt+Up";
    [JsonPropertyName("brightness_down")] public string BrightnessDown { get; set; } = "Ctrl+Alt+Down";
    [JsonPropertyName("open_settings")] public string OpenSettings { get; set; } = "Ctrl+Alt+S";
    [JsonPropertyName("panic_restore")] public string PanicRestore { get; set; } = "Ctrl+Alt+Shift+R";

    public Dictionary<string, string> AsDictionary() => new()
    {
        ["blackout"] = Blackout ?? "",
        ["toggle_icons"] = ToggleIcons ?? "",
        ["cycle_taskbar"] = CycleTaskbar ?? "",
        ["toggle_focus_dim"] = ToggleFocusDim ?? "",
        ["toggle_zones"] = ToggleZones ?? "",
        ["brightness_up"] = BrightnessUp ?? "",
        ["brightness_down"] = BrightnessDown ?? "",
        ["open_settings"] = OpenSettings ?? "",
        ["panic_restore"] = PanicRestore ?? "",
    };

    public void SetByKey(string key, string value)
    {
        switch (key)
        {
            case "blackout": Blackout = value; break;
            case "toggle_icons": ToggleIcons = value; break;
            case "cycle_taskbar": CycleTaskbar = value; break;
            case "toggle_focus_dim": ToggleFocusDim = value; break;
            case "toggle_zones": ToggleZones = value; break;
            case "brightness_up": BrightnessUp = value; break;
            case "brightness_down": BrightnessDown = value; break;
            case "open_settings": OpenSettings = value; break;
            case "panic_restore": PanicRestore = value; break;
        }
    }
}

public sealed class MonitorInfo
{
    public int Index { get; set; }
    [JsonIgnore] public nint HMonitor { get; set; }
    public string Device { get; set; } = "";
    [JsonIgnore] public bool OledHint => FriendlyName.Contains("OLED", StringComparison.OrdinalIgnoreCase);
    public string FriendlyName { get; set; } = "";
    public int RefreshHz { get; set; }
    public bool Primary { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int W { get; set; }
    public int H { get; set; }
    public int Right => X + W;
    public int Bottom => Y + H;
    public bool DdcSupported { get; set; }
    public int? Brightness { get; set; }
    public bool Contains(int px, int py) => px >= X && px < Right && py >= Y && py < Bottom;
}

public sealed class RecoveryState
{
    [JsonPropertyName("dirty")] public bool Dirty { get; set; }
    [JsonPropertyName("desktop_icons_visible")] public bool? DesktopIconsVisible { get; set; }
    [JsonPropertyName("taskbar_appbar_state")] public int? TaskbarAppbarState { get; set; }
    [JsonPropertyName("original_wallpaper")] public string? OriginalWallpaper { get; set; }
    [JsonPropertyName("original_brightness")] public Dictionary<string, int> OriginalBrightness { get; set; } = new();
}

public sealed class DailyBucket
{
    [JsonPropertyName("active_s")] public double ActiveS { get; set; }
    [JsonPropertyName("protected_s")] public double ProtectedS { get; set; }
    [JsonPropertyName("blackouts")] public int Blackouts { get; set; }
}

public sealed class StatsData
{
    [JsonPropertyName("daily")] public Dictionary<string, DailyBucket> Daily { get; set; } = new();
    [JsonPropertyName("total_active_s")] public double TotalActiveS { get; set; }
    [JsonPropertyName("total_protected_s")] public double TotalProtectedS { get; set; }
    [JsonPropertyName("total_blackouts")] public int TotalBlackouts { get; set; }
    [JsonPropertyName("refresh_sessions")] public int RefreshSessions { get; set; }
}

public sealed class DaemonSnapshot
{
    public bool Enabled { get; set; }
    public bool Paused { get; set; }
    public bool Blackout { get; set; }
    public bool IdleDim { get; set; }
    public bool IconsHidden { get; set; }
    public string TaskbarMode { get; set; } = "off";
    public bool FocusDimEnabled { get; set; }
    public bool ZonesEnabled { get; set; }
    public int ZonesCount { get; set; }
    public bool BlackWallpaper { get; set; }
    public double IdleSeconds { get; set; }
    public double SessionActiveS { get; set; }
    public double ReminderLimitS { get; set; }
    public double SessionProgress { get; set; }
    public double TodayActiveS { get; set; }
    public double TodayProtectedS { get; set; }
    public int TodayBlackouts { get; set; }
    public int RefreshSessions { get; set; }
    public List<MonitorInfo> Monitors { get; set; } = new();
    public Dictionary<string, string> RegisteredHotkeys { get; set; } = new();
    public Dictionary<string, string> HotkeyErrors { get; set; } = new();
}
