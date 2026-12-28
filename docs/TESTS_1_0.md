# Test Report — OLED Care v1.0.0

## Environment
- OS: Windows 11 x64 (`10.0.26300.0`)
- Runtime: .NET 8.0 SDK `8.0.428` / Desktop Runtime `8.0.34`
- Monitor tested: Alienware `AW3425DW` (`3440×1440 @ 240 Hz`, DDC/CI supported)

## Automated Checks (`tests/OledCare.Tests`)
- Config normalization clamps bounds and filters invalid zones — **PASS**
- Zone preset creation aligns to monitor geometry — **PASS**
- Global hotkey parser accepts valid specs and rejects invalid specs — **PASS**
- Hygiene session tracker fires reminder once and resets after blackout rest — **PASS**
- Pure `#000000` BMP generator outputs valid uncompressed 24-bit bitmap — **PASS**
- Read-only monitor enumeration via `QueryDisplayConfig` + `dxva2.dll` — **PASS**
- Read-only Windows 11 desktop icon listview probe (`Progman`/`WorkerW`) — **PASS**
- Read-only taskbar handle probe (`Shell_TrayWnd`) — **PASS**
- WPF `SettingsWindow` construction across all 6 tabs + tooltip coverage audit (zero missing tooltips) — **PASS**

## Visual Verification
All 6 tabs were rendered offscreen via `RenderTargetBitmap` and inspected visually:
- `overview.png`, `desktop.png`, `dimming.png`, `zones.png`, `monitors.png`, `system.png`
- Issues found and fixed during inspection:
  1. Replaced stretched oval sidebar status pill (`CornerRadius=99`) with a clean rounded badge (`CornerRadius=10`).
  2. Replaced default light WPF `ComboBox`, `Slider`, `ScrollBar`, and `ToolTip` with full pure-dark templates.
  3. Fixed gap between active cyan `Slider` bar and circular thumb at low values (`Margin='0,0,-7,0'` + `Panel.ZIndex='2'`).
  4. Fixed overly tall single-line hotkey `TextBox` fields (`Height=32`, crisp vertical centering).
  5. Shortened zone preset button label so all buttons align neatly.
  6. Added `FlushPendingEdits` for excluded apps and hotkey fields on window close, and eliminated redundant `OwnedHwnds()` allocation inside `OverlayManager.UpdateFocus`.

## Runtime Measurements
- Single-file EXE size: `490.6 KB` (`win-x64`, framework-dependent `.NET 8`, includes 7-size embedded icon `16`–`256 px`)
- Background tray daemon (before opening Settings): `13.9 MB` private / `48 MB` working set
- Clean shutdown via `WM_QUIT_RESTORE`: `ExitCode 0`, `dirty: false`, zero log errors

## Known Limitations
- Fullscreen HDR rendering of semi-transparent layered overlays and aggressive taskbar hiding depend on Windows compositor behavior and should be spot-checked per monitor firmware/HDR configuration.
- `OledCare.exe` is unsigned; verify the release SHA-256 hash.
