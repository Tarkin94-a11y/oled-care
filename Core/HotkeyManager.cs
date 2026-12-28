using OledCare.Native;

namespace OledCare.Core;

public sealed class HotkeyManager
{
    private static readonly Dictionary<string, uint> SpecialVk = new(StringComparer.OrdinalIgnoreCase)
    {
        ["SPACE"] = 0x20, ["TAB"] = 0x09, ["ENTER"] = 0x0D, ["RETURN"] = 0x0D,
        ["ESC"] = 0x1B, ["ESCAPE"] = 0x1B, ["UP"] = 0x26, ["DOWN"] = 0x28,
        ["LEFT"] = 0x25, ["RIGHT"] = 0x27, ["HOME"] = 0x24, ["END"] = 0x23,
        ["PGUP"] = 0x21, ["PGDN"] = 0x22, ["INSERT"] = 0x2D, ["DELETE"] = 0x2E, ["PAUSE"] = 0x13,
    };

    static HotkeyManager()
    {
        for (int i = 1; i <= 24; i++) SpecialVk[$"F{i}"] = (uint)(0x6F + i);
    }

    private readonly nint _hwnd;
    private readonly Dictionary<int, string> _idToName = new();
    public Dictionary<string, string> Registered { get; } = new();
    public Dictionary<string, string> Errors { get; } = new();

    public HotkeyManager(nint hwnd) => _hwnd = hwnd;

    public static bool TryParse(string spec, out uint mods, out uint vk)
    {
        mods = Win32.MOD_NOREPEAT;
        vk = 0;
        if (string.IsNullOrWhiteSpace(spec)) return false;
        bool hasKey = false;
        foreach (var raw in spec.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var part = raw.ToUpperInvariant();
            switch (part)
            {
                case "CTRL": case "CONTROL": mods |= Win32.MOD_CONTROL; break;
                case "ALT": mods |= Win32.MOD_ALT; break;
                case "SHIFT": mods |= Win32.MOD_SHIFT; break;
                case "WIN": case "SUPER": case "META": mods |= Win32.MOD_WIN; break;
                default:
                    if (SpecialVk.TryGetValue(part, out uint svk))
                    {
                        vk = svk;
                        hasKey = true;
                    }
                    else if (part.Length == 1 && ((part[0] >= 'A' && part[0] <= 'Z') || (part[0] >= '0' && part[0] <= '9')))
                    {
                        vk = part[0];
                        hasKey = true;
                    }
                    else return false;
                    break;
            }
        }
        return hasKey;
    }

    public void UnregisterAll()
    {
        foreach (var id in _idToName.Keys.ToList())
            Win32.UnregisterHotKey(_hwnd, id);
        _idToName.Clear();
        Registered.Clear();
        Errors.Clear();
    }

    public void RegisterMap(Dictionary<string, string> map)
    {
        UnregisterAll();
        int nextId = 100;
        foreach (var (name, spec) in map)
        {
            if (string.IsNullOrWhiteSpace(spec)) continue;
            if (!TryParse(spec, out uint mods, out uint vk))
            {
                Errors[name] = L.T($"Invalid hotkey: {spec}", $"Neplatná zkratka: {spec}");
                continue;
            }
            if (Win32.RegisterHotKey(_hwnd, nextId, mods, vk))
            {
                _idToName[nextId] = name;
                Registered[name] = spec;
                nextId++;
            }
            else
            {
                Errors[name] = L.T($"{spec} is already in use by another app", $"Zkratku {spec} už používá jiná aplikace");
            }
        }
    }

    public string? Resolve(int id) => _idToName.GetValueOrDefault(id);
}
