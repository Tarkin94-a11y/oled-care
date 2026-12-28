namespace OledCare.Core;

public sealed class RecoveryService
{
    public RecoveryState State { get; private set; }

    public RecoveryService()
    {
        State = Storage.LoadJson(Storage.RecoveryPath, () => new RecoveryState());
        State.OriginalBrightness ??= new();
    }

    public bool IsDirty => State.Dirty;

    private void Flush() => Storage.AtomicWriteJson(Storage.RecoveryPath, State);

    public void RecordOnce(string key, object value)
    {
        switch (key)
        {
            case "desktop_icons_visible" when State.DesktopIconsVisible is null && value is bool b:
                State.DesktopIconsVisible = b; State.Dirty = true; Flush(); break;
            case "taskbar_appbar_state" when State.TaskbarAppbarState is null && value is int i:
                State.TaskbarAppbarState = i; State.Dirty = true; Flush(); break;
            case "original_wallpaper" when State.OriginalWallpaper is null && value is string s:
                State.OriginalWallpaper = s; State.Dirty = true; Flush(); break;
        }
    }

    public void RecordBrightnessOnce(string device, int brightness)
    {
        if (!State.OriginalBrightness.ContainsKey(device))
        {
            State.OriginalBrightness[device] = brightness;
            State.Dirty = true;
            Flush();
        }
    }

    public void ClearWallpaper()
    {
        if (State.OriginalWallpaper is not null)
        {
            State.OriginalWallpaper = null;
            Flush();
        }
    }

    public void ClearAll()
    {
        State = new RecoveryState();
        Flush();
    }

    public static List<string> RestoreFromDisk()
    {
        var actions = new List<string>();
        var rec = new RecoveryService();

        try
        {
            bool targetVis = rec.State.DesktopIconsVisible ?? true;
            DesktopIcons.SetVisible(targetVis);
            actions.Add(targetVis
                ? L.T("Desktop icons shown", "Ikony na ploše zobrazeny")
                : L.T("Desktop icons restored to previous (hidden) state", "Ikony vráceny do původního (skrytého) stavu"));
        }
        catch (Exception ex) { Storage.Log("WARN", $"Restore icons: {ex.Message}"); }

        try
        {
            TaskbarController.ShowAllTaskbars();
            if (rec.State.TaskbarAppbarState.HasValue)
                TaskbarController.SetAppBarState(rec.State.TaskbarAppbarState.Value);
            actions.Add(L.T("Taskbar restored", "Hlavní panel (taskbar) obnoven"));
        }
        catch (Exception ex) { Storage.Log("WARN", $"Restore taskbar: {ex.Message}"); }

        if (rec.State.OriginalWallpaper is not null)
        {
            try
            {
                WallpaperService.SetWallpaperPath(rec.State.OriginalWallpaper);
                actions.Add(L.T("Original wallpaper restored", "Původní tapeta obnovena"));
            }
            catch (Exception ex) { Storage.Log("WARN", $"Restore wallpaper: {ex.Message}"); }
        }

        if (rec.State.OriginalBrightness.Count > 0)
        {
            var mons = MonitorService.EnumerateMonitors(includeDdc: false);
            int restored = 0;
            foreach (var (dev, val) in rec.State.OriginalBrightness)
            {
                var mon = mons.FirstOrDefault(m => m.Device.Equals(dev, StringComparison.OrdinalIgnoreCase));
                if (mon is not null && DdcService.SetBrightness(mon.HMonitor, val)) restored++;
            }
            if (restored > 0) actions.Add(L.T($"DDC/CI brightness restored on {restored} monitor(s)", $"Jas DDC/CI obnoven na {restored} monitoru/ech"));
        }

        rec.ClearAll();
        return actions;
    }
}
