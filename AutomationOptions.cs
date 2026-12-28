namespace OledCare;

public sealed class AutomationOptions
{
    public bool ProfilesEnabled { get; set; }
    public bool Schedule { get; set; }
    public int DayStart { get; set; } = 8;
    public int NightStart { get; set; } = 21;
    public int DayPercent { get; set; } = 55;
    public int NightPercent { get; set; } = 25;
    public List<AppProfile> Profiles { get; set; } = Defaults();

    private static List<AppProfile> Defaults() =>
    [
        new(55, 30, 60, 180), new(85, 0, 0, 0),
        new(65, 0, 0, 0), new(20, 50, 30, 90)
    ];

    public void Normalize()
    {
        DayStart = Math.Clamp(DayStart, 0, 23);
        NightStart = Math.Clamp(NightStart, 0, 23);
        DayPercent = Math.Clamp(DayPercent, 0, 100);
        NightPercent = Math.Clamp(NightPercent, 0, 100);
        if (Profiles is not { Count: 4 } || Profiles.Any(p => p == null)) Profiles = Defaults();
        foreach (var p in Profiles)
        {
            p.Apps = (p.Apps ?? []).Where(a => !string.IsNullOrWhiteSpace(a))
                .Select(a => a.Trim().ToLowerInvariant()).Distinct().Take(100).ToList();
            p.Brightness = Math.Clamp(p.Brightness, 0, 100);
            p.Focus = Math.Clamp(p.Focus, 0, 92);
            p.Dim = Math.Clamp(p.Dim, 0, 7200);
            p.Blackout = Math.Clamp(p.Blackout, 0, 14400);
        }
    }

    public AppProfile? Match(string exe)
    {
        if (!ProfilesEnabled) return null;
        foreach (var p in Profiles)
            if (p.Apps.Contains(exe)) return p;
        return null;
    }

    public int? Scheduled(int hour)
    {
        if (!Schedule || DayStart == NightStart) return null;
        bool day = DayStart < NightStart ? hour >= DayStart && hour < NightStart
            : hour >= DayStart || hour < NightStart;
        return day ? DayPercent : NightPercent;
    }
}

public sealed class AppProfile(int brightness, int focus, int dim, int blackout)
{
    public List<string> Apps { get; set; } = [];
    public int Brightness { get; set; } = brightness;
    public int Focus { get; set; } = focus;
    public int Dim { get; set; } = dim;
    public int Blackout { get; set; } = blackout;
    public bool HideIcons { get; set; } = true;
}
