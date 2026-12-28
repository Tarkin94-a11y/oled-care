# Security Policy

## Design guarantees
- **Offline by default** — Settings can query GitHub for release metadata on explicit request. No background checks, automatic installation, telemetry or listening ports.
- **Standard user privileges** — runs `asInvoker` with no administrator requirement. Auto-start writes only to per-user `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
- **Anti-cheat friendly** — uses only passive Windows APIs (`RegisterHotKey`, `GetLastInputInfo`, `GetForegroundWindow`, `ShowWindow`, `SetWindowPos`, `dxva2.dll`). No DLL injection, no game memory reads, no low-level keyboard/mouse hooks.
- **Crash-proof restore** — backs up original Windows state before modifying icons, taskbar, wallpaper, or monitor brightness; restores on exit, shutdown, panic hotkey (`Ctrl+Alt+Shift+R`), dirty restart, or `OledCare.exe --restore`.

## Unsigned executable & SmartScreen
`OledCare.exe` is currently unsigned. See [CODE_SIGNING.md](CODE_SIGNING.md) for SHA-256 verification and building from source.

## Reporting a Vulnerability
Please report security issues privately via GitHub Security Advisories or contact **Tarkin94-a11y** on GitHub. Do not post personal logs or configuration files containing private paths in public issues.
