@echo off
setlocal
cd /d "%~dp0"
dotnet run --project tests\OledCare.Tests\OledCare.Tests.csproj -c Release || exit /b 1
dotnet publish OledCare.csproj -c Release -r win-x64 --no-self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist || exit /b 1
powershell -NoProfile -Command "$h=(Get-FileHash -Algorithm SHA256 -LiteralPath 'dist\OledCare.exe').Hash.ToLower(); \"$h  OledCare.exe\" | Set-Content -Encoding ascii 'dist\OledCare.exe.sha256'" || exit /b 1
echo Build ready in dist\OledCare.exe
endlocal
