using System.Diagnostics;
using System.Windows;
using OledCare.Core;
using OledCare.Native;
using OledCare.UI;

namespace OledCare;

public static class Program
{
    private const string SettingsWindowTitle = Storage.SettingsWindowTitle;

    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Any(a => a.Equals("--restore", StringComparison.OrdinalIgnoreCase)))
            return RunRestore();

        if (args.Any(a => a.Equals("--settings-ui", StringComparison.OrdinalIgnoreCase)))
            return RunSettingsUi(args.Contains("--welcome"));

        if (args.Any(a => a.Equals("--zone-picker", StringComparison.OrdinalIgnoreCase)))
            return RunZonePicker();

        bool openSettingsOnStart = args.Any(a => a.Equals("--settings", StringComparison.OrdinalIgnoreCase));
        return RunDaemon(openSettingsOnStart);
    }

    /// <summary>
    /// Ultra-lean pure Win32 tray daemon — NEVER initializes WPF, DirectWrite, D3D9, or GPU drivers.
    /// </summary>
    private static int RunDaemon(bool openSettingsOnStart)
    {
        using var mutex = new Mutex(initiallyOwned: true, Storage.SingleInstanceMutex, out bool createdNew);
        if (!createdNew)
        {
            var existing = Win32.FindWindowW(Storage.DaemonWindowClass, Storage.DaemonWindowTitle);
            if (existing != 0) Win32.PostMessageW(existing, Win32.WM_OPEN_SETTINGS, 0, 0);
            else FocusExistingSettings();
            return 0;
        }

        DaemonHost? host = null;
        bool exiting = false;

        void Shutdown()
        {
            if (exiting) return;
            exiting = true;
            var hwnd = host?.Hwnd ?? 0;
            host?.Dispose();
            host = null;
            if (hwnd == 0) Win32.PostQuitMessage(0);
        }

        AppDomain.CurrentDomain.ProcessExit += (_, _) => Shutdown();

        try
        {
            bool first = !File.Exists(Storage.ConfigPath);
            host = new DaemonHost();
            host.OpenSettingsRequested += () =>
            {
                if (!FocusExistingSettings())
                {
                    host.WriteStatusFile();
                    SpawnSelf("--settings-ui");
                }
            };
            host.PickZoneRequested += () => SpawnSelf("--zone-picker");
            host.ExitRequested += Shutdown;

            if (first || openSettingsOnStart)
            {
                host.WriteStatusFile();
                SpawnSelf(first ? "--settings-ui --welcome" : "--settings-ui");
            }

            host.RunMessageLoop();
            return 0;
        }
        catch (Exception ex)
        {
            Storage.Log("FATAL", ex.ToString());
            Shutdown();
            return 1;
        }
    }

    /// <summary>
    /// On-demand WPF Settings window running in its own process.
    /// Closing this window frees 100% of WPF/Direct3D9 memory immediately back to Windows.
    /// </summary>
    private static int RunSettingsUi(bool welcome)
    {
        if (FocusExistingSettings()) return 0;

        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        using var backend = new IpcSettingsBackend();
        SettingsWindow? win = null;
        ZonePickerWindow? picker = null;

        void OpenPicker()
        {
            if (picker is { IsLoaded: true }) return;
            if (win is not null) win.Hide();
            picker = new ZonePickerWindow(zone =>
            {
                picker = null;
                if (zone is not null)
                {
                    backend.AddZone(zone);
                    win?.RenderZones();
                }
                if (win is { IsLoaded: true })
                {
                    win.Show();
                    win.Activate();
                }
            });
            picker.Show();
        }

        void ExitDaemonAndUi()
        {
            var daemon = Win32.FindWindowW(Storage.DaemonWindowClass, Storage.DaemonWindowTitle);
            if (daemon != 0) Win32.PostMessageW(daemon, Win32.WM_QUIT_RESTORE, 0, 0);
            win?.Close();
            app.Shutdown(0);
        }

        win = new SettingsWindow(backend, OpenPicker, ExitDaemonAndUi);
        app.MainWindow = win;
        win.Show();
        win.Activate();
        if (welcome) win.Dispatcher.BeginInvoke(win.Welcome);
        app.Run();
        return 0;
    }

    private static int RunZonePicker()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var picker = new ZonePickerWindow(zone =>
        {
            if (zone is not null)
            {
                Storage.AtomicWriteJson(Storage.PickedZonePath, zone);
                var daemon = Win32.FindWindowW(Storage.DaemonWindowClass, Storage.DaemonWindowTitle);
                if (daemon != 0) Win32.PostMessageW(daemon, Win32.WM_ZONE_PICKED, 0, 0);
            }
            app.Shutdown(0);
        });
        picker.Show();
        app.Run();
        return 0;
    }

    private static int RunRestore()
    {
        var existing = Win32.FindWindowW(Storage.DaemonWindowClass, Storage.DaemonWindowTitle);
        if (existing != 0)
        {
            Win32.PostMessageW(existing, Win32.WM_QUIT_RESTORE, 0, 0);
            for (int i = 0; i < 20; i++)
            {
                if (Win32.FindWindowW(Storage.DaemonWindowClass, Storage.DaemonWindowTitle) == 0) break;
                Thread.Sleep(100);
            }
        }
        if (Win32.FindWindowW(Storage.DaemonWindowClass, Storage.DaemonWindowTitle) != 0)
        {
            MessageBox.Show("OLED Care is still closing. / OLED Care se ještě ukončuje.");
            return 1;
        }
        var cfg = AppConfig.Load();
        L.Current = cfg.Language;
        var actions = RecoveryService.RestoreFromDisk();
        MessageBox.Show(
            string.Join(Environment.NewLine, actions.Select(a => "• " + a)),
            L.T("OLED Care — Restore", "OLED Care — Obnova"),
            MessageBoxButton.OK,
            MessageBoxImage.Information);
        return 0;
    }

    private static bool FocusExistingSettings()
    {
        var hwnd = Win32.FindWindowW(null, SettingsWindowTitle);
        if (hwnd == 0) return false;
        Win32.ShowWindow(hwnd, Win32.SW_SHOW);
        Win32.SetForegroundWindow(hwnd);
        return true;
    }

    private static void SpawnSelf(string argument)
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return;
            Process.Start(new ProcessStartInfo
            {
                FileName = exe,
                Arguments = argument,
                UseShellExecute = false,
                WorkingDirectory = AppContext.BaseDirectory,
            });
        }
        catch (Exception ex)
        {
            Storage.Log("ERROR", $"SpawnSelf({argument}) failed: {ex.Message}");
        }
    }
}
