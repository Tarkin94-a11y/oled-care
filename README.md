<p align="center">
  <img src="assets/logo.png" alt="OLED Care logo" width="128" />
</p>

<h1 align="center">OLED Care</h1>

<p align="center">
  <strong>Ultra-lightweight native OLED burn-in protection tray utility for Windows 10/11</strong><br />
  Hide desktop icons and taskbar slivers, dim inactive windows and static UI zones, trigger instant `#000000` blackout and track Pixel Refresh hygiene.
</p>

<p align="center">
  <strong>Desktop</strong> — Safe icon auto-hide · Aggressive taskbar hiding (removes the 2px auto-hide line) · Pure black wallpaper<br />
  <strong>Dimming</strong> — HDR-safe `#000000` idle dim &amp; blackout · Orbiting dim clock · Focus Dimmer · Custom click-through zones<br />
  <strong>Hardware</strong> — Native `dxva2.dll` DDC/CI brightness · Idle brightness drop · Multi-monitor targeting<br />
  <strong>Safety</strong> — Crash-proof recovery · Panic Restore · Passive hotkeys (anti-cheat friendly) · Zero open network ports
</p>

<p align="center">
  <a href="README_CS.md">Czech documentation</a> ·
  <a href="CHANGELOG.md">Changelog</a> ·
  <a href="docs/GUIDE_1_0_EN.md">User Guide</a> ·
  <a href="SECURITY.md">Security</a>
</p>

<p align="center">
  <img alt="Version" src="https://img.shields.io/badge/version-1.1.0-0ea5e9" />
  <img alt="Platform" src="https://img.shields.io/badge/platform-Windows_10%2F11_x64-0078d4" />
  <img alt=".NET" src="https://img.shields.io/badge/.NET-8.0-512bd4" />
  <img alt="Offline" src="https://img.shields.io/badge/network-offline_by_default-10b981" />
  <img alt="License" src="https://img.shields.io/badge/license-GPL--3.0--only-blue" />
</p>

<p align="center">
  <a href="https://ko-fi.com/tarkin94"><img alt="Ko-fi" src="https://img.shields.io/badge/Ko--fi-Support_me-ff5e5b?logo=ko-fi&logoColor=white" /></a>
  <a href="https://paypal.me/Tarkin94"><img alt="PayPal" src="https://img.shields.io/badge/PayPal-Donate-00457C?logo=paypal&logoColor=white" /></a>
</p>

### Optional controls in 1.1.0

- **Dimming → App profiles** lets you assign foreground .exe names to Work, Gaming, Movies or Night. First match wins. A zero timer or Focus value disables that feature. Fullscreen and exclusion rules still apply.
- **Monitors → Day and night brightness** uses local time. Idle drop takes priority over a profile, then the schedule. Equal start hours disable the schedule. OLED hints use the Windows display name only and never change targets.
- **System** offers quick setup, JSON import/export and an optional GitHub release check. No automatic checks or installation. Setup also opens on first run.
- **Ctrl+Alt+Shift+R** restores changes and pauses protection across restarts until **Resume**. Unfinished brightness restores are kept for reconnection. Windows display identifiers can change after recabling.

The tray uses Win32. WPF runs separately for setup and settings. [Release notes](CHANGELOG.md) · [Test report](docs/TESTS_1_0.md) · [Privacy](PRIVACY.md) · [Code signing policy](CODE_SIGNING.md) · [Removal](docs/UNINSTALL.md)

The portable EXE is unsigned. Keep Windows protections enabled and verify the SHA-256 checksum attached to the release.

**[Previous release v1.0.3 for Windows x64](https://github.com/Tarkin94-a11y/oled-care/releases/tag/v1.0.3)** · [Build from source](#build-from-source) · [Screenshots](#screenshots)

## Features

- **Desktop icons auto-hide** — hides `SysListView32` under `Progman`/`WorkerW` without resetting icon layout. Supports *Off*, *Hide when idle*, and *Always hidden* (keeps desktop right-click working).
- **Aggressive taskbar hiding** — fully hides `Shell_TrayWnd` and `Shell_SecondaryTrayWnd` so even the bright 1–2 px Windows auto-hide line disappears. Reveals smoothly on edge hover or when Start / tray popups open.
- **HDR-safe `#000000` idle dim & blackout** — native Win32 GDI layered click-through overlays per target monitor, optional Lissajous-orbiting dim clock, mouse wake deadzone, fullscreen game/video exclusion, and app exclusion list.
- **Focus Dimmer** — non-topmost `#000000` overlay tucked directly behind the active window, dimming bright background windows while keeping owned popups and dialogs sharp.
- **Custom click-through dim zones** — add presets (*Top bar*, *Left/Right sidebar*, *Bottom strip*) or drag directly across the screen with the interactive zone picker.
- **Pure black wallpaper switcher** — generates a tiny `#000000` BMP and backs up your original wallpaper for automatic restore.
- **Hardware DDC/CI brightness** — native `dxva2.dll` brightness slider per monitor and optional idle brightness drop (verified on Alienware AW3425DW 240 Hz).
- **Pixel Refresh hygiene timer** — tracks continuous screen-on time (pauses during blackout/lock), sends a tray reminder (default 4 h), auto-resets after blackout or sleep, and records daily protection stats.
- **Global hotkeys (anti-cheat friendly)** — passive `RegisterHotKey` without DLL injection or low-level keyboard/mouse hooks.
- **Recovery after a crash** — records original OS state in `%LOCALAPPDATA%\OledCare\recovery_state.json` and attempts restoration on exit, shutdown, panic hotkey (`Ctrl+Alt+Shift+R`), or `OledCare.exe --restore`.

## Screenshots

| Overview | Icons &amp; Taskbar | Dimming &amp; Focus |
|:---:|:---:|:---:|
| [![Overview](assets/screenshots/v1.0/overview.png)](assets/screenshots/v1.0/overview.png) | [![Icons and Taskbar](assets/screenshots/v1.0/desktop.png)](assets/screenshots/v1.0/desktop.png) | [![Dimming and Focus](assets/screenshots/v1.0/dimming.png)](assets/screenshots/v1.0/dimming.png) |

| Custom Dim Zones | Monitors &amp; DDC/CI | Hotkeys &amp; System |
|:---:|:---:|:---:|
| [![Dim Zones](assets/screenshots/v1.0/zones.png)](assets/screenshots/v1.0/zones.png) | [![Monitors and Brightness](assets/screenshots/v1.0/monitors.png)](assets/screenshots/v1.0/monitors.png) | [![Hotkeys and System](assets/screenshots/v1.0/system.png)](assets/screenshots/v1.0/system.png) |

## Default Hotkeys

| Hotkey | Action |
|---|---|
| `Ctrl+Alt+B` | Instant OLED Blackout / Wake |
| `Ctrl+Alt+I` | Toggle desktop icons |
| `Ctrl+Alt+T` | Cycle taskbar mode (`Off` / `Native` / `Aggressive`) |
| `Ctrl+Alt+D` | Toggle Focus Dimmer |
| `Ctrl+Alt+Z` | Toggle custom dim zones |
| `Ctrl+Alt+Up` | Increase monitor brightness (DDC/CI) |
| `Ctrl+Alt+Down` | Decrease monitor brightness (DDC/CI) |
| `Ctrl+Alt+S` | Open Settings |
| `Ctrl+Alt+Shift+R` | Emergency Panic Restore all |

## Build from source

Requires Windows 10/11 x64 and the [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
.\build.bat
```

The single-file executable and checksum are written to `dist\OledCare.exe` and `dist\OledCare.exe.sha256`.

## Documentation

- [User guide (EN)](docs/GUIDE_1_0_EN.md) · [Uživatelská příručka (CS)](docs/GUIDE_1_0_CS.md)
- [Czech README](README_CS.md)
- [Test report](docs/TESTS_1_0.md)
- [Security](SECURITY.md) · [Privacy](PRIVACY.md) · [Code signing](CODE_SIGNING.md) · [Uninstall](docs/UNINSTALL.md)

## Support the Project

If **OLED Care** helps protect your display, you can support future development:
- **Buy me a coffee on [Ko-fi](https://ko-fi.com/tarkin94)** or **support via [PayPal.me](https://paypal.me/Tarkin94)**:
  <br />
  <a href="https://ko-fi.com/tarkin94"><img src="https://img.shields.io/badge/Support_on-Ko--fi-ff5e5b?style=for-the-badge&logo=ko-fi&logoColor=white" alt="Support on Ko-fi" /></a>
  <a href="https://paypal.me/Tarkin94"><img src="https://img.shields.io/badge/Donate_via-PayPal-00457C?style=for-the-badge&logo=paypal&logoColor=white" alt="Donate via PayPal" /></a>
- Star this repository and share feedback in [Issues](https://github.com/Tarkin94-a11y/oled-care/issues).

---

## License

Released under the [GNU GPL v3.0 only](LICENSE) — Copyright (c) 2026 **Tarkin94-a11y**.
Provided *"as is"* without warranty of any kind.

This version uses GPL-3.0-only. Earlier MIT releases retain their original terms. Third-party components retain their own licenses.
