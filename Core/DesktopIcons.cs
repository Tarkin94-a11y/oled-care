using OledCare.Native;

namespace OledCare.Core;

public static class DesktopIcons
{
    private static nint FindDefView()
    {
        var progman = Win32.FindWindowW("Progman", null);
        if (progman != 0)
        {
            var dv = Win32.FindWindowExW(progman, 0, "SHELLDLL_DefView", null);
            if (dv != 0) return dv;
        }

        nint found = 0;
        Win32.EnumWindows((hwnd, _) =>
        {
            if (Win32.GetClassName(hwnd) == "WorkerW")
            {
                var dv = Win32.FindWindowExW(hwnd, 0, "SHELLDLL_DefView", null);
                if (dv != 0)
                {
                    found = dv;
                    return false;
                }
            }
            return true;
        }, 0);
        return found;
    }

    public static nint FindTargetHwnd()
    {
        var dv = FindDefView();
        if (dv == 0) return 0;
        var lv = Win32.FindWindowExW(dv, 0, "SysListView32", null);
        return lv != 0 ? lv : dv;
    }

    public static bool? GetVisible()
    {
        var h = FindTargetHwnd();
        return h == 0 ? null : Win32.IsWindowVisible(h);
    }

    public static bool SetVisible(bool visible)
    {
        var h = FindTargetHwnd();
        if (h == 0) return false;
        Win32.ShowWindow(h, visible ? Win32.SW_SHOW : Win32.SW_HIDE);
        return Win32.IsWindowVisible(h) == visible;
    }
}
