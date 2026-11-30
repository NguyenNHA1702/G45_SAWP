@echo off
REM Drops the SAWP database on Windows by invoking reset-db.ps1.
REM Usage: scripts\demo\reset-db.bat [-y]
setlocal
set "ARG="
if /I "%~1"=="-y" set "ARG=-Yes"
if /I "%~1"=="-Yes" set "ARG=-Yes"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0reset-db.ps1" %ARG%
exit /b %ERRORLEVEL%
