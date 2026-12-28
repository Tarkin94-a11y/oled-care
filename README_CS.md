<p align="center">
  <img src="assets/logo.png" alt="OLED Care logo" width="128" />
</p>

<h1 align="center">OLED Care</h1>

<p align="center">
  <strong>Ultra-lehká nativní Windows aplikace na ochranu OLED monitorů proti vypalování</strong><br />
  Automatické skrývání ikon a lišty (včetně 2px linky), čistě černý `#000000` blackout, Focus Dimmer, ztmavovací zóny a připomínky Pixel Refresh.
</p>

<p align="center">
  <a href="README.md">English documentation</a> ·
  <a href="CHANGELOG.md">Seznam změn</a> ·
  <a href="docs/GUIDE_1_0_CS.md">Uživatelská příručka</a> ·
  <a href="SECURITY.md">Bezpečnost</a>
</p>

## Volitelné funkce 1.1.0

- **Stmívání → Profily aplikací** nabízí čtyři profily podle aktivního programu. Zadej jeden název .exe na řádek. Platí první shoda. Nula vypne daný časovač nebo Focus Dimmer. Výjimky pro aplikace a celou obrazovku zůstávají platné.
- **Monitory → Denní a noční jas** používá místní čas. Přednost má ztmavení při nečinnosti, pak profil a nakonec časový plán. Shodné časy plán vypnou. Označení OLED vychází jen z názvu displeje a nemění výběr monitorů.
- **Systém** nabízí průvodce, přenos nastavení přes JSON a ruční ověření verze na GitHubu. Průvodce se otevře také při prvním spuštění. Importuj jen vlastní důvěryhodné zálohy.
- **Ctrl+Alt+Shift+R** pozastaví ochranu i po restartu až do volby **Pokračovat**. Neúspěšná obnova jasu se zkusí znovu po připojení monitoru. Po změně kabeláže se může změnit označení displeje ve Windows.

## Co aplikace umí
- **Ikony na ploše:** režim *Vypnuto / Skrýt při nečinnosti / Vždy skryté* bez rozhození rozložení ikon (pravý klik na plochu dál funguje).
- **Hlavní panel (taskbar):** *Vypnuto / Nativní auto-hide / Agresivní skrytí* — skryje celé okno lišty, takže na OLEDu neprosvítá ani tenká 1–2 px čára. Při najetí na okraj nebo otevření Start menu se lišta plynule zobrazí.
- **HDR-safe `#000000` stmívání & Blackout:** nativní Win32 GDI click-through vrstvy pro vybrané monitory, posuvné tlumené hodiny (dráha Lissajous), práh probuzení myší proti chvění senzoru a výjimky pro fullscreen hry/video.
- **Focus Dimmer:** ztmaví pozadí a neaktivní okna za právě aktivním oknem.
- **Vlastní ztmavovací zóny:** rychlé předvolby nebo interaktivní výběr obdélníku myší přímo na obrazovce.
- **Čistě černá tapeta:** vygeneruje `#000000` BMP a bezpečně zazálohuje původní tapetu.
- **DDC/CI hardwarový jas:** nativní ovládání jasu přes `dxva2.dll` (ověřeno na Alienware AW3425DW 240 Hz) s volitelným snížením jasu při nečinnosti.
- **Hygiena panelu (Pixel Refresh):** počítadlo nepřetržitého svícení (výchozí limit 4 hod), automatický reset po blackoutu nebo spánku PC a denní statistiky.
- **Bez připojení na pozadí:** 0 otevřených portů, žádné hooky ani DLL injekce (pouze pasivní `RegisterHotKey`).
- **Crash-proof obnova:** původní stav ikon, lišty, tapety i jasu se ukládá do `%LOCALAPPDATA%\OledCare\recovery_state.json`. Nouzová obnova: `OledCare.exe --restore`.

## Spuštění
- **Tiše do tray oblasti:** spusť `OledCare.exe` (pak dvojklik na ikonu v trayi nebo `Ctrl+Alt+S` otevře nastavení).
- **Rovnou s nastavením:** `OledCare.exe --settings`.
- **Nouzová obnova všeho:** `OledCare.exe --restore` nebo `Restore OLED Care.cmd`.

## Výchozí klávesové zkratky
| Zkratka | Akce |
|---|---|
| `Ctrl+Alt+B` | Okamžitý Blackout OLED / Probuzení |
| `Ctrl+Alt+I` | Skrýt / zobrazit ikony na ploše |
| `Ctrl+Alt+T` | Přepnout režim hlavního panelu |
| `Ctrl+Alt+D` | Zapnout / vypnout Focus Dimmer |
| `Ctrl+Alt+Z` | Zapnout / vypnout ztmavovací zóny |
| `Ctrl+Alt+Up` | Zvýšit jas monitoru (DDC/CI) |
| `Ctrl+Alt+Down` | Snížit jas monitoru (DDC/CI) |
| `Ctrl+Alt+S` | Otevřít nastavení |
| `Ctrl+Alt+Shift+R` | Nouzové obnovení vše (Panic) |

## Sestavení ze zdrojového kódu
Vyžaduje Windows 10/11 x64 a [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).
```powershell
.\build.bat
```
Hotový single-file soubor vznikne v `dist\OledCare.exe` spolu s `dist\OledCare.exe.sha256`.

## Licence
Vydáno pod licencí [GNU GPL verze 3 (GPL-3.0-only)](LICENSE) — Copyright (c) 2026 **Tarkin94-a11y**.

Pro tuto verzi platí GPL-3.0-only. Dřívější vydání pod MIT i komponenty třetích stran si ponechávají původní licence.
