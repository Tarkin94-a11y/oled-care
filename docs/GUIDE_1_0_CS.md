# OLED Care v1.0.0 — Uživatelská příručka (CS)

## První spuštění
1. Spusť `OledCare.exe` — poběží tiše v systémové liště (tray oblasti).
2. Dvojklikem na ikonu v trayi (nebo zkratkou `Ctrl+Alt+S`) otevřeš nastavení.
   - Aplikaci lze spustit i rovnou s oknem pomocí `OledCare.exe --settings`.
3. Najeď myší na libovolný přepínač, posuvník, rozbalovací seznam, tlačítko nebo ikonku `?` pro podrobnou nápovědu.

## Doporučené nastavení pro OLED monitor
- **Ikony na ploše:** *Skrýt při nečinnosti* (`30 s`) nebo *Vždy skryté*.
- **Hlavní panel:** *Agresivní skrytí (bez linky)* odstraní i tenkou 1–2 px prosvítající linku Windows auto-hide lišty. Najetím myši k okraji nebo stiskem klávesy Windows se lišta opět zobrazí.
- **Stmívání a blackout:** např. jemné ztmavení po `120 s` (`62 %`), plný `#000000` blackout po `300 s`, zapnuté posuvné hodiny (`28`, posun po `30 s`) a zapnuté *Nestmívat při fullscreen videu / hře*.
- **Ztmavovací zóny:** tlačítkem *Vybrat zónu myší* snadno označíš lištu prohlížeče, postranní panel Discordu nebo herní HUD.
- **Připomínka Pixel Refresh:** `240 min` (4 hod) odpovídá cyklu většiny QD-OLED / WOLED panelů.

## Reálné limity
- Software snižuje zátěž panelu, ale **nenahrazuje** hardwarový Pixel Refresh v menu monitoru.
- Dostupnost DDC/CI jasu závisí na monitoru, kabelu, KVM přepínači a režimu HDR.
- Kdykoli potřebuješ vše vrátit do výchozího stavu, použij `Ctrl+Alt+Shift+R`, tlačítko *Obnovit vše (Panic)* nebo `OledCare.exe --restore`.
