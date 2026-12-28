using System.Windows;
using OledCare.Core;
using OledCare.Native;
using OledCare.UI;

namespace OledCare;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Any(a => a.Equals("--restore", StringComparison.OrdinalIgnoreCase)))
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
            var actions = RecoveryService.RestoreFromDisk();
            MessageBox.Show(
                string.Join(Environment.NewLine, actions.Select(a => "• " + a)),
                "OLED Care — Obnova dokončena",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return 0;
        }

        using var mutex = new Mutex(initiallyOwned: true, Storage.SingleInstanceMutex, out bool createdNew);
        if (!createdNew)
        {
            var existing = Win32.FindWindowW(Storage.DaemonWindowClass, Storage.DaemonWindowTitle);
            if (existing != 0) Win32.PostMessageW(existing, Win32.WM_OPEN_SETTINGS, 0, 0);
            return 0;
        }

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SettingsWindow? settingsWin = null;
        ZonePickerWindow? pickerWin = null;
        DaemonHost? host = null;

        void OpenSettings()
        {
            if (host is null) return;
            if (settingsWin is { IsLoaded: true })
            {
                if (settingsWin.WindowState == WindowState.Minimized) settingsWin.WindowState = WindowState.Normal;
                settingsWin.Activate();
                return;
            }
            settingsWin = new SettingsWindow(host, OpenPicker, ExitCleanly);
            settingsWin.Closed += (_, _) =>
            {
                settingsWin = null;
                // Trim WPF visual tree memory immediately when Settings closes
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: false);
            };
            settingsWin.Show();
            settingsWin.Activate();
        }

        void OpenPicker()
        {
            if (host is null || pickerWin is { IsLoaded: true }) return;
            bool restoreSettings = settingsWin is { IsVisible: true };
            if (restoreSettings) settingsWin!.Hide();

            pickerWin = new ZonePickerWindow(zone =>
            {
                pickerWin = null;
                if (zone is not null)
                {
                    host.AddZone(zone);
                    settingsWin?.RenderZones();
                }
                if (restoreSettings && settingsWin is { IsLoaded: true })
                {
                    settingsWin.Show();
                    settingsWin.Activate();
                }
            });
            pickerWin.Show();
        }

        void ExitCleanly()
        {
            settingsWin?.Close();
            pickerWin?.Close();
            host?.Dispose();
            host = null;
            app.Shutdown(0);
        }

        app.Exit += (_, _) => host?.Dispose();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => host?.Dispose();
        app.DispatcherUnhandledException += (_, e) =>
        {
            Storage.Log("FATAL", e.Exception.ToString());
            host?.Dispose();
            e.Handled = false;
        };

        try
        {
            host = new DaemonHost();
            host.OpenSettingsRequested += OpenSettings;
            host.PickZoneRequested += OpenPicker;
            host.ExitRequested += ExitCleanly;

            if (args.Any(a => a.Equals("--settings", StringComparison.OrdinalIgnoreCase)))
                OpenSettings();

            app.Run();
            return 0;
        }
        catch (Exception ex)
        {
            Storage.Log("FATAL", ex.ToString());
            host?.Dispose();
            MessageBox.Show(ex.Message, "OLED Care — Chyba spuštění", MessageBoxButton.OK, MessageBoxImage.Error);
            return 1;
        }
    }
}
