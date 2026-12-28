using System.Text;
using OledCare.Native;

namespace OledCare.Core;

public static class WallpaperService
{
    public static readonly string BlackBmpPath = Path.Combine(Storage.AssetsDir, "oled_black.bmp");

    public static string EnsureBlackBmp()
    {
        Directory.CreateDirectory(Storage.AssetsDir);
        if (File.Exists(BlackBmpPath) && new FileInfo(BlackBmpPath).Length > 54)
            return BlackBmpPath;

        const int w = 16, h = 16;
        const int rowBytes = w * 3;
        const int pixelBytes = rowBytes * h;
        const int fileSize = 14 + 40 + pixelBytes;

        using var ms = new MemoryStream(fileSize);
        using var bw = new BinaryWriter(ms);
        bw.Write((byte)'B'); bw.Write((byte)'M');
        bw.Write(fileSize); bw.Write(0); bw.Write(54);
        bw.Write(40); bw.Write(w); bw.Write(h);
        bw.Write((ushort)1); bw.Write((ushort)24);
        bw.Write(0); bw.Write(pixelBytes);
        bw.Write(2835); bw.Write(2835);
        bw.Write(0); bw.Write(0);
        bw.Write(new byte[pixelBytes]);
        File.WriteAllBytes(BlackBmpPath, ms.ToArray());
        return BlackBmpPath;
    }

    public static string GetWallpaperPath()
    {
        var sb = new StringBuilder(1024);
        return Win32.SystemParametersInfoW(Win32.SPI_GETDESKWALLPAPER, (uint)sb.Capacity, sb, 0)
            ? sb.ToString()
            : "";
    }

    public static bool SetWallpaperPath(string path) =>
        Win32.SystemParametersInfoW(Win32.SPI_SETDESKWALLPAPER, 0, path, Win32.SPIF_UPDATEINIFILE | Win32.SPIF_SENDCHANGE);

    public static bool EnableBlack(RecoveryService recovery)
    {
        var bmp = EnsureBlackBmp();
        var cur = GetWallpaperPath();
        if (!string.IsNullOrEmpty(cur) && string.Equals(Path.GetFullPath(cur), Path.GetFullPath(bmp), StringComparison.OrdinalIgnoreCase))
            return true;
        recovery.RecordOnce("original_wallpaper", cur);
        return SetWallpaperPath(bmp);
    }

    public static bool Restore(RecoveryService recovery)
    {
        var orig = recovery.State.OriginalWallpaper;
        if (orig is null) return false;
        bool ok = SetWallpaperPath(orig);
        if (ok) recovery.ClearWallpaper();
        return ok;
    }
}
