@echo off
rem Builds Trout-ulator and starts it.
rem A release build compiled ahead of time: it starts faster than a Debug build.
echo Building Trout-ulator, this can take a minute...
dotnet publish "%~dp0src\TroutUlator.App" -c Release -r win-x64 --self-contained false -o "%~dp0bin\daily" -v quiet --nologo
if errorlevel 1 (
    echo.
    echo Build failed. If Trout-ulator is already running from this folder, close it first.
    pause
    exit /b 1
)
start "" "%~dp0bin\daily\TroutUlator.exe" %*
