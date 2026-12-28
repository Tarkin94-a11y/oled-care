using System.Runtime.InteropServices;
using OledCare.Native;

namespace OledCare.Core;

public static class MonitorService
{
    public static List<MonitorInfo> EnumerateMonitors(bool includeDdc = true)
    {
        var friendly = GetFriendlyNames();
        var list = new List<MonitorInfo>();

        Win32.EnumDisplayMonitors(0, 0, (nint hmon, nint hdc, ref Win32.RECT rc, nint data) =>
        {
            var info = new Win32.MONITORINFOEXW { cbSize = (uint)Marshal.SizeOf<Win32.MONITORINFOEXW>() };
            if (Win32.GetMonitorInfoW(hmon, ref info))
            {
                var dev = info.szDevice ?? "";
                friendly.TryGetValue(dev, out var meta);
                var mon = new MonitorInfo
                {
                    HMonitor = hmon,
                    Device = dev,
                    FriendlyName = string.IsNullOrWhiteSpace(meta.Name) ? dev : meta.Name,
                    RefreshHz = meta.Hz,
                    Primary = (info.dwFlags & Win32.MONITORINFOF_PRIMARY) != 0,
                    X = info.rcMonitor.Left,
                    Y = info.rcMonitor.Top,
                    W = info.rcMonitor.Right - info.rcMonitor.Left,
                    H = info.rcMonitor.Bottom - info.rcMonitor.Top,
                };
                if (includeDdc)
                {
                    var b = DdcService.GetBrightness(hmon);
                    mon.DdcSupported = b.Supported;
                    mon.Brightness = b.Current;
                }
                list.Add(mon);
            }
            return true;
        }, 0);

        list.Sort((a, b) =>
        {
            int cmp = b.Primary.CompareTo(a.Primary);
            if (cmp != 0) return cmp;
            cmp = a.X.CompareTo(b.X);
            return cmp != 0 ? cmp : a.Y.CompareTo(b.Y);
        });
        for (int i = 0; i < list.Count; i++) list[i].Index = i;
        return list;
    }

    public static List<MonitorInfo> FilterTargets(List<MonitorInfo> all, List<string> targets)
    {
        if (targets.Count == 0) return all;
        var set = new HashSet<string>(targets, StringComparer.OrdinalIgnoreCase);
        var matched = all.Where(m => set.Contains(m.Device)).ToList();
        return matched.Count > 0 ? matched : all;
    }

    public static MonitorInfo? FindMonitorForRect(List<MonitorInfo> mons, int x1, int y1, int x2, int y2)
    {
        MonitorInfo? best = null;
        long bestArea = 0;
        foreach (var m in mons)
        {
            int ix1 = Math.Max(x1, m.X);
            int iy1 = Math.Max(y1, m.Y);
            int ix2 = Math.Min(x2, m.Right);
            int iy2 = Math.Min(y2, m.Bottom);
            if (ix2 > ix1 && iy2 > iy1)
            {
                long area = (long)(ix2 - ix1) * (iy2 - iy1);
                if (area > bestArea) { bestArea = area; best = m; }
            }
        }
        return best;
    }

    private static Dictionary<string, (string Name, int Hz)> GetFriendlyNames()
    {
        var map = new Dictionary<string, (string, int)>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (Win32.GetDisplayConfigBufferSizes(Win32.QDC_ONLY_ACTIVE_PATHS, out uint pathCount, out uint modeCount) != 0 || pathCount == 0)
                return map;
            var paths = new Win32.DISPLAYCONFIG_PATH_INFO[pathCount];
            var modes = new Win32.DISPLAYCONFIG_MODE_INFO[Math.Max(1u, modeCount)];
            if (Win32.QueryDisplayConfig(Win32.QDC_ONLY_ACTIVE_PATHS, ref pathCount, paths, ref modeCount, modes, 0) != 0)
                return map;

            for (int i = 0; i < pathCount; i++)
            {
                var p = paths[i];
                var src = new Win32.DISPLAYCONFIG_SOURCE_DEVICE_NAME
                {
                    header = new Win32.DISPLAYCONFIG_DEVICE_INFO_HEADER
                    {
                        type = Win32.DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME,
                        size = (uint)Marshal.SizeOf<Win32.DISPLAYCONFIG_SOURCE_DEVICE_NAME>(),
                        adapterId = p.sourceInfo.adapterId,
                        id = p.sourceInfo.id,
                    },
                };
                if (Win32.DisplayConfigGetDeviceInfo(ref src) != 0) continue;

                var tgt = new Win32.DISPLAYCONFIG_TARGET_DEVICE_NAME
                {
                    header = new Win32.DISPLAYCONFIG_DEVICE_INFO_HEADER
                    {
                        type = Win32.DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME,
                        size = (uint)Marshal.SizeOf<Win32.DISPLAYCONFIG_TARGET_DEVICE_NAME>(),
                        adapterId = p.targetInfo.adapterId,
                        id = p.targetInfo.id,
                    },
                };
                if (Win32.DisplayConfigGetDeviceInfo(ref tgt) != 0) continue;

                var rr = p.targetInfo.refreshRate;
                int hz = rr.Denominator > 0 ? (int)Math.Round((double)rr.Numerator / rr.Denominator) : 0;
                if (!string.IsNullOrWhiteSpace(src.viewGdiDeviceName))
                    map[src.viewGdiDeviceName] = ((tgt.monitorFriendlyDeviceName ?? "").Trim(), hz);
            }
        }
        catch { }
        return map;
    }
}
