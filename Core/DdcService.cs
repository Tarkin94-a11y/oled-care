using OledCare.Native;

namespace OledCare.Core;

public static class DdcService
{
    public readonly record struct BrightnessResult(bool Supported, int? Current);

    public static BrightnessResult GetBrightness(nint hMonitor)
    {
        if (hMonitor == 0) return new(false, null);
        try
        {
            if (!Win32.GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out uint count) || count == 0)
                return new(false, null);
            var arr = new Win32.PHYSICAL_MONITOR[count];
            if (!Win32.GetPhysicalMonitorsFromHMONITOR(hMonitor, count, arr))
                return new(false, null);
            try
            {
                for (int i = 0; i < count; i++)
                {
                    if (Win32.GetMonitorBrightness(arr[i].hPhysicalMonitor, out uint mn, out uint cur, out uint mx))
                    {
                        int pct = mx > mn ? (int)Math.Round((cur - mn) * 100.0 / (mx - mn)) : (int)cur;
                        return new(true, Math.Clamp(pct, 0, 100));
                    }
                }
            }
            finally
            {
                Win32.DestroyPhysicalMonitors(count, arr);
            }
        }
        catch { }
        return new(false, null);
    }

    public static bool SetBrightness(nint hMonitor, int percent)
    {
        if (hMonitor == 0) return false;
        int pct = Math.Clamp(percent, 0, 100);
        try
        {
            if (!Win32.GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out uint count) || count == 0)
                return false;
            var arr = new Win32.PHYSICAL_MONITOR[count];
            if (!Win32.GetPhysicalMonitorsFromHMONITOR(hMonitor, count, arr))
                return false;
            try
            {
                bool ok = false;
                for (int i = 0; i < count; i++)
                {
                    if (!Win32.GetMonitorBrightness(arr[i].hPhysicalMonitor, out uint mn, out _, out uint mx))
                        continue;
                    uint target = (uint)Math.Round(mn + (mx - mn) * (pct / 100.0));
                    if (Win32.SetMonitorBrightness(arr[i].hPhysicalMonitor, target))
                        ok = true;
                }
                return ok;
            }
            finally
            {
                Win32.DestroyPhysicalMonitors(count, arr);
            }
        }
        catch
        {
            return false;
        }
    }
}
