@echo off
rem Rebuild Traffic Wonder (PC Edition) -> dist\TrafficWonder
rem Wraps build.ps1 with -ExecutionPolicy Bypass so it works even when unsigned
rem PowerShell scripts are blocked by the system policy. Never waits for a keypress.
setlocal
set "HERE=%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%HERE%build.ps1" %*
exit /b %errorlevel%
