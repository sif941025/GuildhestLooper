@echo off
setlocal
cd /d "%~dp0"
title Guildhest Looper v1.0.2 - Build DLL
echo ==================================================
echo   Guildhest Looper v1.0.2 - Build Launcher
echo ==================================================
echo.
echo Starting the build script...
echo The command window will remain open after the build.
echo.
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build.ps1"
set "BUILD_EXIT=%ERRORLEVEL%"
echo.
echo ==================================================
echo   PowerShell exit code: %BUILD_EXIT%
echo ==================================================
echo.
echo Press any key to close this window.
pause >nul
endlocal & exit /b %BUILD_EXIT%
