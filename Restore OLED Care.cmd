@echo off
if exist "%~dp0OledCare.exe" (
    "%~dp0OledCare.exe" --restore
) else if exist "%~dp0dist\OledCare.exe" (
    "%~dp0dist\OledCare.exe" --restore
) else if exist "%~dp0publish\OledCare.exe" (
    "%~dp0publish\OledCare.exe" --restore
) else (
    echo OledCare.exe nebyl nalezen.
    pause
)
