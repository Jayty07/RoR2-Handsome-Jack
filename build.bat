@echo off
setlocal
cd /d "%~dp0"
where dotnet >nul 2>nul
if errorlevel 1 (
  echo The .NET SDK isn't installed. Get the .NET 8 SDK from https://dotnet.microsoft.com/download/dotnet/8.0
  echo then run this file again.
  pause
  exit /b 1
)
echo Building Handsome Jack (first run downloads the game and R2API libraries, about a minute)...
dotnet build -c Release
if errorlevel 1 (
  echo.
  echo Build failed. Copy the error lines above into the chat and they'll get fixed.
  pause
  exit /b 1
)
echo.
echo Done. In r2modman: Settings ^> Import local mod ^> pick the zip in the "dist" folder.
start "" "%~dp0dist"
pause
