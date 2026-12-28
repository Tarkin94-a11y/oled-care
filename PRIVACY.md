# Privacy and local data

**OLED Care** is **100% offline**. It makes zero network requests, opens zero listening TCP/UDP ports, requires no account, and collects no telemetry or analytics.

All local state is stored exclusively under `%LOCALAPPDATA%\OledCare\`:
- `config.json` — user preferences, hotkeys, dim zones, excluded executable names.
- `recovery_state.json` — temporary backup of desktop icon visibility, taskbar state, original wallpaper path, and original DDC/CI brightness so Windows can be restored cleanly after exit or crash.
- `stats.json` — local daily counts of active time, protected time, blackout count, and Pixel Refresh resets (trimmed to 90 days).
- `assets\oled_black.bmp` — generated tiny `#000000` bitmap used only when black wallpaper mode is enabled.
- `oled_care_native.log` — local error log (written only on warnings/errors).

Foreground window checks (`GetForegroundWindow`, process executable name) happen purely in memory to apply exclusion lists, fullscreen detection, and Start/popup awareness. No screen captures, screenshots, or keystrokes are recorded.

To delete all local data, see [UNINSTALL.md](docs/UNINSTALL.md).
