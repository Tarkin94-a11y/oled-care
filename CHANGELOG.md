# Changelog

## v1.1.0 — 2026-12-28
- Keep failed restores pending. Capture brightness again for each automatic cycle. Leave untouched desktop icons alone.
- Pause protection until explicit Resume after Panic, including across restarts.
- Serialize DDC/CI work off the tray thread and combine rapid requests.
- Add optional foreground profiles, day/night brightness, OLED name hints, quick setup, settings backup and a manual release check.

## v1.0.3 — 2026-12-28
- **English default & instant EN/CS language switcher:**
  - The entire application — Settings UI, every hover tooltip, tray menu, brightness OSD (`Brightness: XX %`), blackout clock subtitle, Zone Picker, hotkey errors, notifications, and `--restore` dialog — now defaults to **English (`"en"`)**.
  - Added a live **Language / Jazyk** selector (`English` / `Čeština`) under *Hotkeys & System* so users can switch between English and Czech instantly without restarting.
  - Updated all repository screenshots in `assets/screenshots/v1.0/` to English.
  - Fixed Czech tray tooltip format specifier (`:02d` → `:00`).
  - Added `TestLocalization` check to `tests/OledCare.Tests`.

## v1.0.2 — 2026-12-28
- **Brightness hotkeys & instant tray control:**
  - Added global DDC/CI hardware brightness hotkeys: `Ctrl+Alt+Up` (increase) and `Ctrl+Alt+Down` (decrease) with configurable step size (`1–50 %`, default `10 %`) in Settings → *Monitory & Jas*.
  - Added **Jas monitoru (X %)** submenu right at the top of the tray right-click menu with one-click `+step %`, `−step %`, and instant `100 % → 0 %` presets (current level checked).
  - Added an ultra-lightweight native Win32 GDI click-through brightness OSD pill (`Jas: XX %` + slim cyan progress bar, auto-hides after `1.4 s`, zero external dependencies).
  - Manual brightness adjustments via hotkey, tray menu, or Settings slider now persist naturally instead of being overwritten on exit (automatic idle brightness drop remains crash-safely restored).
  - Tray tooltip now includes current target monitor brightness when DDC/CI is supported.

## v1.0.1 — 2026-12-28
- **Massive background RAM optimization (96.5% reduction in Task Manager Private Working Set):**
  - Split the single `OledCare.exe` into an ultra-lean pure Win32 tray daemon (never loads WPF, `wpfgfx_cor3`, `D3DCompiler_47`, `d3d9.dll`, or GPU driver DLLs) and on-demand child processes for Settings (`--settings-ui`) and Zone Picker (`--zone-picker`). Closing Settings returns 100% of WPF/Direct3D9 memory immediately to Windows.
  - Added GC & runtime memory tuning (`ConcurrentGarbageCollection=false`, `RetainVMGarbageCollection=false`, `TieredPGO=false`, `GarbageCollectionAdaptationMode=0`) and one-time post-init working-set trim.
  - Eliminated per-tick collection allocations in `DaemonHost` and `OverlayManager`, switched to adaptive `250 ms` / `1000 ms` polling, and wrote `status.json` only while Settings is open.
  - Measured on Windows 11 x64: **Task Manager Private Working Set dropped from `81.9 MB` (post-Settings) to `2.2 MB` at startup / `2.9 MB` post-Settings** (Working Set: `188.6 MB` → `11.5–13.5 MB`, Private Bytes: `122.7 MB` → `10.2 MB`, `0` WPF/GPU DLLs loaded in daemon).

## v1.0.0 — 2026-12-28
- Initial native C# / .NET 8 single-file Windows x64 release (`OledCare.exe`, ~491 KB).
- Completely redesigned OLED-black (`#000000`) WPF settings interface:
  - Fixed stretched oval sidebar status badge into a crisp rounded badge.
  - Custom dark templates for `ComboBox` + dropdown popup, `Slider` (seamless active bar into thumb), `ScrollBar`, `Button` (hover/pressed/disabled states), `TextBox` (crisp 32 px single-line hotkey fields), and `ToolTip`.
  - Embedded multi-size crescent shield logo (`16`–`256 px`) and vector sidebar icons.
  - Added detailed Czech hover tooltips (with subtle `?` badges) to every switch, slider, dropdown, button, KPI card, status chip, and hotkey input.
  - Live bidirectional sync between global hotkeys / tray actions and open Settings controls, plus automatic TextBox edit flush on close.
- Full Win32 protection suite:
  - Desktop icon hiding (`SysListView32` under `Progman`/`WorkerW`), layout-safe.
  - Taskbar control: *Off* / *Native auto-hide* / *Aggressive hiding* (removes 1–2 px auto-hide line, Start/popup aware).
  - HDR-safe `#000000` idle dimmer & blackout with Lissajous-orbiting clock and mouse wake deadzone.
  - Focus Dimmer positioned directly behind the active window.
  - Custom click-through dim zones + presets + interactive mouse drag zone picker.
  - Pure black `#000000` wallpaper switcher with backup/restore.
  - Native `dxva2.dll` DDC/CI hardware brightness control and idle brightness drop.
  - Pixel Refresh session hygiene timer, tray reminders, auto-reset on blackout/sleep, and daily stats.
  - Crash-proof recovery (`recovery_state.json`) and `OledCare.exe --restore` CLI mode.
- Added automated test runner (`tests/OledCare.Tests`) with `--ci` and `--screenshots` modes, GitHub Actions Windows build workflow, `build.bat`, and repository documentation.
