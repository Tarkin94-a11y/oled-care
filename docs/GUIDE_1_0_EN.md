# OLED Care v1.0.0 — User Guide (EN)

## First run
1. Start `OledCare.exe` (it starts silently in the system tray).
2. Double-click the OLED Care tray icon (or press `Ctrl+Alt+S`) to open Settings.
   - You can also launch directly with `OledCare.exe --settings`.
3. Hover over any toggle, slider, dropdown, button, or `?` badge for a detailed tooltip explanation.

## Recommended setup for OLED monitors
- **Desktop icons:** *Hide when idle* (`30 s`) or *Always hidden*.
- **Taskbar:** *Aggressive hide (no sliver)* removes even the 1–2 px Windows auto-hide line. Move the mouse to the bottom edge (or press the Windows key) to reveal it.
- **Idle dim & blackout:** e.g., soft dim at `120 s` (`62%`), full `#000000` blackout at `300 s`, orbiting dim clock enabled (`28`, shift every `30 s`), fullscreen pause enabled.
- **Custom dim zones:** click *Pick zone on screen* to drag over browser toolbars, Discord sidebars, or persistent HUDs.
- **Brightness hotkeys:** press `Ctrl+Alt+Up` / `Ctrl+Alt+Down` anytime, or right-click the tray icon → *Monitor brightness*.
- **Language:** English by default; switch to Czech anytime under *Hotkeys & System*.
- **Pixel Refresh reminder:** `240 min` (4 hours) matches most QD-OLED / WOLED panel cycles.

## Important limitations
- Software protection complements — but does **not** replace — your monitor firmware's hardware Pixel Refresh / Compensation Cycle.
- DDC/CI brightness availability depends on the monitor, cable, KVM switch, and HDR mode.
- Always use `OledCare.exe --restore` (or `Ctrl+Alt+Shift+R`) if you ever want everything reset instantly.
