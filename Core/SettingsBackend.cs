using OledCare.Native;

namespace OledCare.Core;

public interface ISettingsBackend : IDisposable
{
    AppConfig Config { get; }
    event Action? StateChanged;
    DaemonSnapshot GetSnapshot();
    void SaveAndApplyConfig();
    void AddZone(DimZone zone);
    void ExecuteAction(TrayAction action);
    void PanicRestore();
    bool SetMonitorBrightness(int index, int percent);
}

public sealed class InProcessSettingsBackend : ISettingsBackend
{
    private readonly DaemonHost _host;
    public InProcessSettingsBackend(DaemonHost host)
    {
        _host = host;
        _host.StateChanged += OnChanged;
    }

    private void OnChanged() => StateChanged?.Invoke();
    public AppConfig Config => _host.Config;
    public event Action? StateChanged;
    public DaemonSnapshot GetSnapshot() => _host.GetSnapshot();
    public void SaveAndApplyConfig() => _host.SaveAndApplyConfig();
    public void AddZone(DimZone zone) => _host.AddZone(zone);
    public void ExecuteAction(TrayAction action) => _host.ExecuteAction(action);
    public void PanicRestore() => _host.PanicRestore();
    public bool SetMonitorBrightness(int index, int percent) => _host.SetMonitorBrightness(index, percent);
    public void Dispose() => _host.StateChanged -= OnChanged;
}

public sealed class IpcSettingsBackend : ISettingsBackend
{
    private readonly System.Threading.Timer _poll;
    private DaemonSnapshot _cached;
    private bool _disposed;

    public AppConfig Config { get; private set; }
    public event Action? StateChanged;

    public IpcSettingsBackend()
    {
        Config = AppConfig.Load();
        L.Current = Config.Language;
        _cached = LoadSnapshotFromDisk();
        _poll = new System.Threading.Timer(_ =>
        {
            if (_disposed) return;
            _cached = LoadSnapshotFromDisk();
            StateChanged?.Invoke();
        }, null, 1000, 1500);
    }

    private static nint DaemonHwnd() => Win32.FindWindowW(Storage.DaemonWindowClass, Storage.DaemonWindowTitle);

    private static DaemonSnapshot LoadSnapshotFromDisk()
    {
        var snap = Storage.LoadJson(Storage.StatusPath, () => new DaemonSnapshot());
        if (snap.Monitors.Count == 0)
            snap.Monitors = MonitorService.EnumerateMonitors(includeDdc: true);
        return snap;
    }

    public DaemonSnapshot GetSnapshot() => _cached;

    public void SaveAndApplyConfig()
    {
        Config.Save();
        var h = DaemonHwnd();
        if (h != 0) Win32.PostMessageW(h, Win32.WM_RELOAD_CONFIG, 0, 0);
        _cached = LoadSnapshotFromDisk();
        StateChanged?.Invoke();
    }

    public void AddZone(DimZone zone)
    {
        Config.Zones.Items.Add(zone);
        Config.Zones.Enabled = true;
        SaveAndApplyConfig();
    }

    public void ExecuteAction(TrayAction action)
    {
        var h = DaemonHwnd();
        if (h != 0) Win32.PostMessageW(h, Win32.WM_ACTION, (nuint)action, 0);
        if (action == TrayAction.PanicRestore)
        {
            Thread.Sleep(120);
            Config = AppConfig.Load();
        }
        Thread.Sleep(60);
        _cached = LoadSnapshotFromDisk();
        StateChanged?.Invoke();
    }

    public void PanicRestore() => ExecuteAction(TrayAction.PanicRestore);

    public bool SetMonitorBrightness(int index, int percent)
    {
        int idx = Math.Clamp(index, 0, 255);
        int pct = Math.Clamp(percent, 0, 100);
        var h = DaemonHwnd();
        if (h != 0)
        {
            Win32.PostMessageW(h, Win32.WM_SET_BRIGHTNESS, (nuint)idx, pct);
            return true;
        }
        var mons = MonitorService.EnumerateMonitors(includeDdc: false);
        return idx < mons.Count && DdcService.SetBrightness(mons[idx].HMonitor, pct);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _poll.Dispose();
    }
}
