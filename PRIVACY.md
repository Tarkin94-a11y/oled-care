# Privacy and local data

The tray process works offline. There is no telemetry, account or listening port. Only clicking **Check for updates** in Settings makes an HTTPS request to GitHub for the latest release. GitHub receives the connection IP address and an OLED-Care user agent. No settings, display data or app names are sent. Opening the release page is a separate choice.

Exported JSON includes app names, display selections, zones and hotkeys. It excludes statistics and recovery data. Only import backups you trust.

Apart from user-selected exports, local data is stored under `%LOCALAPPDATA%\OledCare\`:
- `paused.flag` — keeps emergency pause active until Resume.
- `config.json` — user preferences, hotkeys, dim zones, excluded executable names.
- `recovery_state.json` — temporary backup of desktop icon visibility, taskbar state, original wallpaper path, and original DDC/CI brightness so Windows can be restored cleanly after exit or crash.
- `stats.json` — local daily counts of active time, protected time, blackout count, and Pixel Refresh resets (trimmed to 90 days).
- `assets\oled_black.bmp` — generated tiny `#000000` bitmap used only when black wallpaper mode is enabled.
- `oled_care_native.log` — local error log (written only on warnings/errors).

Foreground window checks (`GetForegroundWindow`, process executable name) happen purely in memory to apply exclusion lists, fullscreen detection, and Start/popup awareness. No screen captures, screenshots, or keystrokes are recorded.

To delete all local data, see [UNINSTALL.md](docs/UNINSTALL.md).
