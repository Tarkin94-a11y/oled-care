# Uninstalling OLED Care

1. Right-click the OLED Care tray icon and select **Ukončit a obnovit vše** (or run `OledCare.exe --restore`). This cleanly restores desktop icons, taskbar state, original wallpaper, and DDC/CI brightness.
2. If you enabled auto-start, toggle it off in **Zkratky & Systém** before exiting, or delete the `OledCare` value under:
   `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`
3. Delete `OledCare.exe`.
4. Optionally delete saved settings and logs:
   ```powershell
   Remove-Item -Recurse -Force "$env:LOCALAPPDATA\OledCare"
   ```
