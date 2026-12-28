# Code Signing Policy

The `v1.0.0` release of **OLED Care** (`OledCare.exe`) is **not Authenticode-signed**.

Because every unsigned release generates a new file hash without prior Microsoft SmartScreen reputation, Windows may display *"Windows protected your PC"*.

## How to verify before running
1. Verify the SHA-256 hash against `OledCare.exe.sha256` attached to the GitHub Release:
   ```powershell
   Get-FileHash -Algorithm SHA256 .\OledCare.exe
   ```
2. Inspect the reproducible build workflow in `.github/workflows/build-windows.yml`.
3. Optionally build from source locally with `build.bat` (requires .NET 8.0 SDK).

If code signing is introduced in a future release, the certificate fingerprint and verification steps will be documented here.
