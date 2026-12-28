using System.Collections.Concurrent;

namespace OledCare.Core;

// One short-lived worker for all physical display calls. Only the latest
// requested change per display survives a burst of slider/hotkey events.
internal sealed class BrightnessQueue(RecoveryService recovery)
{
    private enum Mode { Probe, Manual, Automatic, Restore }
    private sealed record Request(MonitorInfo Monitor, Mode Kind, int? Value, int Generation);
    private readonly Dictionary<string, Request> _pending = new();
    private readonly Dictionary<string, int?> _desired = new();
    private readonly Dictionary<string, int> _manual = new();
    private readonly ConcurrentQueue<(Request Request, int? Value)> _results = new();
    private Task? _worker;
    private volatile int _generation;

    public void Refresh(List<MonitorInfo> monitors)
    {
        lock (_pending)
        {
            _generation++;
            _desired.Clear();
            _manual.Clear();
            _pending.Clear();
            foreach (var m in monitors) Enqueue(m, Mode.Probe);
        }
    }

    public int? Current(MonitorInfo m) => _manual.TryGetValue(m.Device, out var v) ? v : m.Brightness;

    public void Manual(MonitorInfo m, int value)
    {
        _manual[m.Device] = value;
        Enqueue(m, Mode.Manual, value);
    }

    public void Automatic(MonitorInfo m, int? value, int? restore = null)
    {
        if (_desired.TryGetValue(m.Device, out var last) && last == value) return;
        _desired[m.Device] = value;
        if (_manual.ContainsKey(m.Device)) return;
        if (value.HasValue) Enqueue(m, Mode.Automatic, value);
        else if (last.HasValue) Enqueue(m, Mode.Restore, restore);
    }

    private void Enqueue(MonitorInfo m, Mode kind, int? value = null)
    {
        lock (_pending)
        {
            _pending[m.Device] = new(m, kind, value, _generation);
            _worker ??= Task.Run(Drain);
        }
    }

    private void Drain()
    {
        while (true)
        {
            Request r;
            lock (_pending)
            {
                if (_pending.Count == 0) { _worker = null; return; }
                r = _pending.First().Value;
                _pending.Remove(r.Monitor.Device);
            }
            int? result = null;
            try
            {
                if (r.Kind == Mode.Manual) Thread.Sleep(65);
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    if (attempt > 0) Thread.Sleep(150 * attempt);
                    lock (_pending)
                        if (r.Generation != _generation || _pending.ContainsKey(r.Monitor.Device)) break;
                    result = Apply(r);
                    if (result.HasValue || r.Kind == Mode.Probe && recovery.Original(r.Monitor.Device) == null) break;
                }
            }
            catch (Exception ex) { Storage.Log("WARN", ex.Message); }
            _results.Enqueue((r, result));
        }
    }

    private int? Apply(Request r)
    {
        var m = r.Monitor;
        var original = recovery.Original(m.Device);
        if (r.Kind == Mode.Probe && original == null)
            return DdcService.GetBrightness(m.HMonitor).Current;
        int? target = r.Value ?? original;
        if (r.Kind == Mode.Automatic && original == null)
        {
            if (DdcService.GetBrightness(m.HMonitor).Current is not int before) return null;
            if (before == target) return before;
            recovery.RecordBrightnessOnce(m.Device, before);
        }
        if ((r.Kind == Mode.Restore && original == null) || target == null) return DdcService.GetBrightness(m.HMonitor).Current;
        if (r.Generation != _generation || !DdcService.SetBrightness(m.HMonitor, target.Value)) return null;
        if (r.Kind != Mode.Automatic) recovery.ClearBrightness(m.Device);
        return target;
    }

    public bool Collect(Action<MonitorInfo, int> show)
    {
        if (_results.IsEmpty) return false;
        while (_results.TryDequeue(out var pair))
        {
            var (r, value) = pair;
            if (r.Generation != _generation) continue;
            var m = r.Monitor;
            if (r.Kind == Mode.Manual && _manual.GetValueOrDefault(m.Device, -1) == r.Value)
                _manual.Remove(m.Device);
            if (value == null) continue;
            m.DdcSupported = true;
            m.Brightness = value;
            if (r.Kind == Mode.Manual) show(m, value.Value);
        }
        return true;
    }

    public void RestoreAll(List<MonitorInfo> monitors, bool closing = false)
    {
        _desired.Clear();
        _manual.Clear();
        Task? work;
        lock (_pending)
        {
            _generation++;
            _pending.Clear();
            bool busy = _worker != null;
            foreach (var m in monitors)
                if (recovery.Original(m.Device).HasValue || busy || !m.DdcSupported && !closing)
                    Enqueue(m, Mode.Probe);
            work = _worker;
        }
        if (closing) work?.Wait(1600);
    }
}
