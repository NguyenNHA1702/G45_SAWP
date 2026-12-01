@echo off
rem Moves the school clock (dev only) by days, at 07:30 or the given HH:MM.
rem Usage: scripts\demo\clock-shift.bat forward | back | +N | -N [HH:MM]
rem Needs the API running on :5299 in Development. Calls clock-shift.ps1 (PowerShell is built into Windows).
if "%~1"=="" (
    echo Usage: %~nx0 forward ^| back ^| +N ^| -N [HH:MM]
    echo Examples: %~nx0 forward      %~nx0 -5 08:10
    exit /b 1
)
if "%~2"=="" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0clock-shift.ps1" "%~1"
) else (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0clock-shift.ps1" "%~1" "%~2"
)
exit /b %ERRORLEVEL%
