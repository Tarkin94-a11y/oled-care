namespace OledCare.Core;

public sealed class HygieneTracker
{
    private readonly StatsData _stats;
    private double _lastFlushS;
    private bool _wasBlackout;

    public double SessionActiveS { get; private set; }
    public double RestAccumulatorS { get; private set; }
    public bool RemindedThisSession { get; private set; }
    public int RefreshSessions => _stats.RefreshSessions;
    public int TotalBlackouts => _stats.TotalBlackouts;

    public HygieneTracker()
    {
        _stats = Storage.LoadJson(Storage.StatsPath, () => new StatsData());
        _stats.Daily ??= new();
    }

    private DailyBucket TodayBucket()
    {
        var key = DateTime.Today.ToString("yyyy-MM-dd");
        if (!_stats.Daily.TryGetValue(key, out var b))
        {
            b = new DailyBucket();
            _stats.Daily[key] = b;
        }
        return b;
    }

    public DailyBucket Today => TodayBucket();

    public bool Tick(double dt, bool isBlackout, bool isDimmed, bool isLocked, HygieneConfig cfg)
    {
        if (dt <= 0 || dt > 30) return false;
        var bucket = TodayBucket();

        if (isBlackout && !_wasBlackout)
        {
            _stats.TotalBlackouts++;
            bucket.Blackouts++;
        }
        _wasBlackout = isBlackout;

        bool resting = isBlackout || isLocked;
        if (resting)
        {
            RestAccumulatorS += dt;
            _stats.TotalProtectedS += dt;
            bucket.ProtectedS += dt;
            double autoResetS = cfg.AutoResetBlackoutMinutes * 60.0;
            if (SessionActiveS > 0 && RestAccumulatorS >= autoResetS)
                ResetSession(countRefresh: true);
        }
        else
        {
            RestAccumulatorS = 0;
            SessionActiveS += dt;
            _stats.TotalActiveS += dt;
            bucket.ActiveS += dt;
            if (isDimmed)
            {
                _stats.TotalProtectedS += dt;
                bucket.ProtectedS += dt;
            }
        }

        _lastFlushS += dt;
        if (_lastFlushS >= 60.0)
        {
            Save();
            _lastFlushS = 0;
        }

        if (!cfg.Enabled || resting) return false;
        double limitS = cfg.ReminderMinutes * 60.0;
        if (SessionActiveS >= limitS && !RemindedThisSession)
        {
            RemindedThisSession = true;
            return true;
        }
        return false;
    }

    public void OnWakeFromSleep(double sleepSeconds, HygieneConfig cfg)
    {
        if (sleepSeconds >= cfg.AutoResetSleepMinutes * 60.0)
            ResetSession(countRefresh: true);
    }

    public void ResetSession(bool countRefresh = false)
    {
        SessionActiveS = 0;
        RestAccumulatorS = 0;
        RemindedThisSession = false;
        if (countRefresh) _stats.RefreshSessions++;
        Save();
    }

    public void Save()
    {
        var keys = _stats.Daily.Keys.OrderBy(k => k).ToList();
        if (keys.Count > 90)
            foreach (var old in keys.Take(keys.Count - 90))
                _stats.Daily.Remove(old);
        Storage.AtomicWriteJson(Storage.StatsPath, _stats);
    }
}
