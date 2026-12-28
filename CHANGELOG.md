# Changelog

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
