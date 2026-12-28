using System.Text.Json;
using System.Text.Json.Serialization;

namespace OledCare;

public static class Storage
{
    public const string AppName = "OledCare";
    public const string DaemonWindowClass = "OledCareNativeDaemonWindow";
    public const string DaemonWindowTitle = "OledCareNativeDaemon";
    public const string SettingsWindowTitle = "OLED Care — Settings";
    public const string SingleInstanceMutex = @"Local\OledCare_SingleInstance_v1";

    public static readonly string DataDir = ResolveDataDir();
    public static readonly string ConfigPath = Path.Combine(DataDir, "config.json");
    public static readonly string StatusPath = Path.Combine(DataDir, "status.json");
    public static readonly string PickedZonePath = Path.Combine(DataDir, "last_picked_zone.json");
    public static readonly string RecoveryPath = Path.Combine(DataDir, "recovery_state.json");
    public static readonly string StatsPath = Path.Combine(DataDir, "stats.json");
    public static readonly string AssetsDir = Path.Combine(DataDir, "assets");
    public static readonly string LogPath = Path.Combine(DataDir, "oled_care_native.log");

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    private static string ResolveDataDir()
    {
        var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var path = string.IsNullOrWhiteSpace(baseDir)
            ? Path.Combine(AppContext.BaseDirectory, "data")
            : Path.Combine(baseDir, AppName);
        Directory.CreateDirectory(path);
        return path;
    }

    public static T LoadJson<T>(string path, Func<T> fallback) where T : class
    {
        try
        {
            if (!File.Exists(path))
                return fallback();
            var raw = File.ReadAllText(path);
            return JsonSerializer.Deserialize<T>(raw, JsonOptions) ?? fallback();
        }
        catch
        {
            return fallback();
        }
    }

    public static void AtomicWriteJson<T>(string path, T value)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        var tmp = Path.Combine(dir ?? ".", $".{Path.GetFileName(path)}.{Environment.TickCount64}.tmp");
        try
        {
            var json = JsonSerializer.Serialize(value, JsonOptions);
            File.WriteAllText(tmp, json);
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            throw;
        }
    }

    private static readonly object LogLock = new();

    public static void Log(string level, string message)
    {
        try
        {
            lock (LogLock)
            {
                var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{level}] {message}{Environment.NewLine}";
                File.AppendAllText(LogPath, line);
            }
        }
        catch { }
    }
}
