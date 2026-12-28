using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using OledCare;
using OledCare.Core;
using OledCare.Native;
using OledCare.UI;

namespace OledCare.Tests;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length >= 2 && args[0] == "--screenshots")
            return CaptureScreenshots(args[1]);
        bool ci = args.Any(a => a == "--ci");

        Run("Config normalization clamps bounds", TestConfigNormalize);
        Run("Default language is English with CS switch", TestLocalization);
        Run("Zone preset creation matches monitor", TestZonePresets);
        Run("Hotkey parser valid & invalid specs", TestHotkeys);
        Run("Hygiene tracker reminder & auto-reset", TestHygiene);
        Run("Black BMP generator creates valid #000000 BMP", TestBlackBmp);
        if (!ci)
        {
            Run("Read-only monitor enumeration", TestMonitors);
            Run("Read-only desktop icons probe", TestDesktopIcons);
            Run("Read-only taskbar probe", TestTaskbar);
            Run("SettingsWindow UI construction & tooltips audit", TestSettingsUiAndTooltips);
        }

        Console.WriteLine($"Result: {_passed} passed, {_failed} failed.");
        return _failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action body)
    {
        try
        {
            body();
            _passed++;
            Console.WriteLine($"  [OK] {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine($"  [FAIL] {name}: {ex.Message}");
        }
    }

    private static void Assert(bool cond, string msg)
    {
        if (!cond) throw new InvalidOperationException(msg);
    }

    private static void TestConfigNormalize()
    {
        var cfg = new AppConfig();
        cfg.DesktopIcons.Mode = "bogus";
        cfg.DesktopIcons.IdleSeconds = -10;
        cfg.Taskbar.Mode = "invalid";
        cfg.Taskbar.RevealDelayMs = 99999;
        cfg.IdleDim.DimOpacity = 9.0;
        cfg.IdleDim.ExcludedApps = [" MPV.EXE ", "mpv.exe", ""];
        cfg.Zones.Items = [new DimZone { W = 2, H = 2 }, new DimZone { Name = "OK", W = 100, H = 50, Opacity = 2.0 }];
        cfg.Normalize();

        Assert(cfg.DesktopIcons.Mode == "idle", "DesktopIcons.Mode fallback");
        Assert(cfg.DesktopIcons.IdleSeconds == 5, "DesktopIcons.IdleSeconds clamped");
        Assert(cfg.Taskbar.Mode == "aggressive", "Taskbar.Mode fallback");
        Assert(cfg.Taskbar.RevealDelayMs == 2000, "Taskbar.RevealDelayMs clamped");
        Assert(Math.Abs(cfg.IdleDim.DimOpacity - 0.98) < 0.001, "IdleDim.DimOpacity clamped");
        Assert(cfg.IdleDim.ExcludedApps.Count == 1 && cfg.IdleDim.ExcludedApps[0] == "mpv.exe", "ExcludedApps cleaned");
        Assert(cfg.Zones.Items.Count == 1 && Math.Abs(cfg.Zones.Items[0].Opacity - 1.0) < 0.001, "Tiny zone filtered & opacity clamped");
    }

    private static void TestLocalization()
    {
        var fresh = new AppConfig();
        Assert(fresh.Language == "en", $"Expected default 'en', got '{fresh.Language}'");
        Assert(L.Normalize("cs") == "cs", "cs normalize");
        Assert(L.Normalize("de") == "en", "unknown falls back to en");
        L.Current = "en";
        Assert(L.T("Brightness", "Jas") == "Brightness", "en text");
        L.Current = "cs";
        Assert(L.T("Brightness", "Jas") == "Jas", "cs text");
        L.Current = "en";
    }

    private static void TestZonePresets()
    {
        var mon = new MonitorInfo { Device = @"\\.\DISPLAY1", X = 0, Y = 0, W = 3440, H = 1440 };
        var z = AppConfig.CreatePreset("browser_top", mon);
        Assert(z.W == 3440 && z.H >= 72, "browser_top dims wrong");
        var r = AppConfig.CreatePreset("right_sidebar", mon);
        Assert(r.X + r.W == 3440, "right_sidebar misaligned");
    }

    private static void TestHotkeys()
    {
        Assert(HotkeyManager.TryParse("Ctrl+Alt+B", out uint m1, out uint k1)
            && m1 == (Win32.MOD_NOREPEAT | Win32.MOD_CONTROL | Win32.MOD_ALT) && k1 == 'B', "Ctrl+Alt+B");
        Assert(HotkeyManager.TryParse("Ctrl+Alt+Shift+R", out uint m2, out uint k2)
            && m2 == (Win32.MOD_NOREPEAT | Win32.MOD_CONTROL | Win32.MOD_ALT | Win32.MOD_SHIFT) && k2 == 'R', "Ctrl+Alt+Shift+R");
        Assert(HotkeyManager.TryParse("Alt+F12", out _, out uint k3) && k3 == 0x7B, "Alt+F12");
        Assert(HotkeyManager.TryParse("Ctrl+Alt+Up", out uint m4, out uint k4)
            && m4 == (Win32.MOD_NOREPEAT | Win32.MOD_CONTROL | Win32.MOD_ALT) && k4 == 0x26, "Ctrl+Alt+Up");
        Assert(HotkeyManager.TryParse("Ctrl+Alt+Down", out _, out uint k5) && k5 == 0x28, "Ctrl+Alt+Down");
        Assert(!HotkeyManager.TryParse("", out _, out _), "empty invalid");
        Assert(!HotkeyManager.TryParse("Ctrl+Alt", out _, out _), "mods-only invalid");
        Assert(!HotkeyManager.TryParse("Ctrl+WeirdKey", out _, out _), "unknown key invalid");
    }

    private static void TestHygiene()
    {
        var statsBackup = File.Exists(Storage.StatsPath) ? File.ReadAllText(Storage.StatsPath) : null;
        try
        {
            var tr = new HygieneTracker();
            tr.ResetSession(countRefresh: false);
            var cfg = new HygieneConfig { Enabled = true, ReminderMinutes = 1, AutoResetBlackoutMinutes = 1 };
            bool fired = false;
            for (int i = 0; i < 12; i++) fired |= tr.Tick(5.5, false, false, false, cfg);
            Assert(fired, "reminder should fire");
            Assert(!tr.Tick(5.0, false, false, false, cfg), "reminder should not repeat");
            for (int i = 0; i < 13; i++) tr.Tick(5.0, true, false, false, cfg);
            Assert(tr.SessionActiveS == 0 && !tr.RemindedThisSession, "rest resets session");
        }
        finally
        {
            if (statsBackup is not null) File.WriteAllText(Storage.StatsPath, statsBackup);
            else if (File.Exists(Storage.StatsPath)) File.Delete(Storage.StatsPath);
        }
    }

    private static void TestBlackBmp()
    {
        var path = WallpaperService.EnsureBlackBmp();
        var bytes = File.ReadAllBytes(path);
        Assert(bytes.Length > 54 && bytes[0] == 'B' && bytes[1] == 'M', "invalid BMP header");
        int declared = BitConverter.ToInt32(bytes, 2);
        Assert(declared == bytes.Length, "BMP size mismatch");
        Assert(bytes.Skip(54).All(b => b == 0), "BMP pixels not pure black");
    }

    private static void TestMonitors()
    {
        var mons = MonitorService.EnumerateMonitors(includeDdc: true);
        Assert(mons.Count >= 1 && mons[0].W > 0 && mons[0].H > 0, "no active monitor");
    }

    private static void TestDesktopIcons()
    {
        Assert(DesktopIcons.FindTargetHwnd() != 0, "icon listview missing");
        Assert(DesktopIcons.GetVisible().HasValue, "icon visibility unknown");
    }

    private static void TestTaskbar()
    {
        Assert(Win32.FindWindowW("Shell_TrayWnd", null) != 0, "primary taskbar missing");
    }

    private static void TestSettingsUiAndTooltips()
    {
        var cfgBackup = File.Exists(Storage.ConfigPath) ? File.ReadAllText(Storage.ConfigPath) : null;
        var safeCfg = new AppConfig { Taskbar = new() { Mode = "off" }, DesktopIcons = new() { Mode = "off" }, IdleDim = new() { Enabled = false } };
        try
        {
            safeCfg.Save();
            using var host = new DaemonHost();
            var win = new SettingsWindow(host, () => { }, () => { });
            // Force layout offscreen and verify all interactive controls exist with tooltips
            win.ShowActivated = false;
            win.Left = -10000; win.Top = -10000;
            win.Show();
            win.UpdateLayout();

            int missingTips = 0;
            int totalControls = 0;
            void Walk(DependencyObject node)
            {
                if (node is System.Windows.Controls.Primitives.ButtonBase or System.Windows.Controls.Slider or System.Windows.Controls.ComboBox or System.Windows.Controls.TextBox)
                {
                    totalControls++;
                    var tip = System.Windows.Controls.ToolTipService.GetToolTip(node);
                    if (tip is null && node is FrameworkElement fe)
                    {
                        var p = VisualTreeHelper.GetParent(fe);
                        if (p is FrameworkElement pfe) tip = System.Windows.Controls.ToolTipService.GetToolTip(pfe);
                    }
                    if (tip is null)
                    {
                        missingTips++;
                        Console.WriteLine($"    missing tip on {node.GetType().Name}: {(node is System.Windows.Controls.ContentControl cc ? cc.Content : "")}");
                    }
                    // Skip template internals of compound controls
                    if (node is System.Windows.Controls.ComboBox or System.Windows.Controls.Slider or System.Windows.Controls.TextBox)
                        return;
                }
                if (node is System.Windows.Controls.Primitives.ScrollBar) return;
                int cnt = VisualTreeHelper.GetChildrenCount(node);
                for (int i = 0; i < cnt; i++) Walk(VisualTreeHelper.GetChild(node, i));
            }
            foreach (var tab in new[] { "overview", "desktop", "dimming", "zones", "monitors", "system" })
            {
                win.SelectTabForCapture(tab);
                win.UpdateLayout();
            }
            Walk(win);
            win.Close();
            Assert(totalControls >= 15, $"too few controls walked: {totalControls}");
            Assert(missingTips == 0, $"{missingTips} interactive controls missing tooltips");
        }
        finally
        {
            if (cfgBackup is not null) File.WriteAllText(Storage.ConfigPath, cfgBackup);
            else if (File.Exists(Storage.ConfigPath)) File.Delete(Storage.ConfigPath);
        }
    }

    private sealed class ScreenshotBackend : ISettingsBackend
    {
        public AppConfig Config { get; }
        public event Action? StateChanged { add { } remove { } }
        private readonly DaemonSnapshot _snap;
        public ScreenshotBackend(AppConfig cfg, DaemonSnapshot snap) { Config = cfg; _snap = snap; }
        public DaemonSnapshot GetSnapshot() => _snap;
        public void SaveAndApplyConfig() { }
        public void AddZone(DimZone zone) => Config.Zones.Items.Add(zone);
        public void ExecuteAction(TrayAction action) { }
        public void PanicRestore() { }
        public bool SetMonitorBrightness(int index, int percent) => true;
        public void Dispose() { }
    }

    private static int CaptureScreenshots(string outDir)
    {
        Directory.CreateDirectory(outDir);
            L.Current = "en";
            var demoCfg = new AppConfig
        {
            Language = "en",
            Enabled = true,
            DesktopIcons = new() { Mode = "idle", IdleSeconds = 30 },
            Taskbar = new() { Mode = "aggressive" },
            IdleDim = new() { Enabled = true, DimAfterSeconds = 120, DimOpacity = 0.62, BlackoutAfterSeconds = 300 },
            FocusDim = new() { Enabled = false, Opacity = 0.48 },
            Ddc = new() { StepPercent = 10, IdleBrightness = 10 },
            Zones = new()
            {
                Enabled = true,
                Items =
                [
                    new DimZone { Name = "Browser top bar", MonitorDevice = @"\\.\DISPLAY1", X = 0, Y = 0, W = 3440, H = 112, Opacity = 0.72, Enabled = true },
                    new DimZone { Name = "Discord left sidebar", MonitorDevice = @"\\.\DISPLAY1", X = 0, Y = 112, W = 280, H = 1280, Opacity = 0.64, Enabled = true },
                ],
            },
        };
        var mons = MonitorService.EnumerateMonitors(includeDdc: true);
        var snap = new DaemonSnapshot
        {
            Enabled = true,
            TaskbarMode = "aggressive",
            ZonesEnabled = true,
            ZonesCount = 2,
            IdleSeconds = 2,
            SessionActiveS = 1800,
            ReminderLimitS = 14400,
            SessionProgress = 1800.0 / 14400.0,
            TodayActiveS = 300,
            Monitors = mons,
            RegisteredHotkeys = demoCfg.Hotkeys.AsDictionary(),
        };
        using var backend = new ScreenshotBackend(demoCfg, snap);
        var win = new SettingsWindow(backend, () => { }, () => { })
        {
            Width = 980, Height = 720, ShowActivated = false, Left = -10000, Top = -10000,
        };
        win.Show();
        foreach (var (tab, file) in new[]
        {
            ("overview", "overview.png"),
            ("desktop", "desktop.png"),
            ("dimming", "dimming.png"),
            ("zones", "zones.png"),
            ("monitors", "monitors.png"),
            ("system", "system.png"),
        })
        {
            win.SelectTabForCapture(tab);
            win.Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
            win.UpdateLayout();
            if (win.Content is FrameworkElement fe)
            {
                int w = Math.Max(1, (int)Math.Round(fe.ActualWidth));
                int h = Math.Max(1, (int)Math.Round(fe.ActualHeight));
                var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(fe);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                using var fs = File.Create(Path.Combine(outDir, file));
                enc.Save(fs);
            }
        }
        win.Close();
        Console.WriteLine($"Captured 6 screenshots to {outDir}");
        return 0;
    }
}
