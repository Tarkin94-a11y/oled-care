using System.Runtime.CompilerServices;

namespace OledCare.Core;

public sealed class RecoveryService
{
    public RecoveryState State { get; }

    public RecoveryService()
    {
        State = Storage.LoadJson(Storage.RecoveryPath, () => new RecoveryState());
        State.OriginalBrightness ??= new();
    }

    public bool IsDirty => State.Dirty;

    private void Flush()
    {
        State.Dirty = State.DesktopIconsVisible.HasValue || State.TaskbarAppbarState.HasValue ||
            State.OriginalWallpaper != null || State.OriginalBrightness.Count > 0;
        Storage.AtomicWriteJson(Storage.RecoveryPath, State);
    }

    [MethodImpl(MethodImplOptions.Synchronized)]
    public void RecordOnce(string key, object value)
    {
        switch (key)
        {
            case "desktop_icons_visible" when State.DesktopIconsVisible is null && value is bool b:
                State.DesktopIconsVisible = b; Flush(); break;
            case "taskbar_appbar_state" when State.TaskbarAppbarState is null && value is int i:
                State.TaskbarAppbarState = i; Flush(); break;
            case "original_wallpaper" when State.OriginalWallpaper is null && value is string s:
                State.OriginalWallpaper = s; Flush(); break;
        }
    }

    [MethodImpl(MethodImplOptions.Synchronized)]
    public void RecordBrightnessOnce(string device, int brightness)
    {
        if (!State.OriginalBrightness.ContainsKey(device))
        {
            State.OriginalBrightness[device] = brightness;
            try { Flush(); }
            catch { State.OriginalBrightness.Remove(device); throw; }
        }
    }

    [MethodImpl(MethodImplOptions.Synchronized)]
    public void ClearWallpaper() { State.OriginalWallpaper = null; Flush(); }
    [MethodImpl(MethodImplOptions.Synchronized)]
    public void ClearIcons() { State.DesktopIconsVisible = null; Flush(); }
    [MethodImpl(MethodImplOptions.Synchronized)]
    private void ClearTaskbar() { State.TaskbarAppbarState = null; Flush(); }
    [MethodImpl(MethodImplOptions.Synchronized)]
    public void ClearBrightness(string device)
    {
        if (State.OriginalBrightness.Remove(device)) Flush();
    }

    [MethodImpl(MethodImplOptions.Synchronized)]
    public int? Original(string device) =>
        State.OriginalBrightness.TryGetValue(device, out int value) ? value : null;

    public bool RestoreIcons()
    {
        if (State.DesktopIconsVisible is not bool visible) return true;
        if (!DesktopIcons.SetVisible(visible)) return false;
        ClearIcons();
        return true;
    }

    public bool RestoreBar()
    {
        if (State.TaskbarAppbarState is not int value) return true;
        if (Native.Win32.FindWindowW("Shell_TrayWnd", null) == 0) return false;
        TaskbarController.SetAppBarState(value);
        if (TaskbarController.GetAppBarState() != value) return false;
        ClearTaskbar();
        return true;
    }

    public List<string> RestoreDesktop()
    {
        var result = new List<string>();
        void Attempt(Func<bool> restore, string label)
        {
            try { if (restore()) result.Add(label); }
            catch (Exception ex) { Storage.Log("WARN", $"{label}: {ex.Message}"); }
        }
        if (State.DesktopIconsVisible.HasValue)
            Attempt(RestoreIcons, L.T("Desktop icons restored", "Ikony obnoveny"));
        if (State.TaskbarAppbarState.HasValue)
            Attempt(() => { TaskbarController.ShowAllTaskbars(); return RestoreBar(); },
                L.T("Taskbar restored", "Hlavní panel obnoven"));
        if (State.OriginalWallpaper != null)
            Attempt(() => WallpaperService.Restore(this), L.T("Wallpaper restored", "Tapeta obnovena"));
        return result;
    }

    public static List<string> RestoreFromDisk()
    {
        var rec = new RecoveryService();
        var result = rec.RestoreDesktop();
        if (rec.State.OriginalBrightness.Count > 0)
            foreach (var m in MonitorService.EnumerateMonitors(false))
                if (rec.Original(m.Device) is int v && DdcService.SetBrightness(m.HMonitor, v))
                {
                    rec.ClearBrightness(m.Device);
                    result.Add($"{m.FriendlyName}: {v}%");
                }
        if (rec.IsDirty) result.Add(L.T("Some changes are still pending. Reconnect displays and retry.",
            "Část změn čeká na obnovu. Připoj monitory a zkus to znovu."));
        else if (result.Count == 0) result.Add(L.T("No pending changes.", "Žádné změny k obnovení."));
        return result;
    }
}
