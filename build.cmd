@echo off
setlocal
set "ps=powershell.exe"
where.exe pwsh.exe >nul 2>&1 && set "ps=pwsh.exe"
"%ps%" -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" %*
exit /b %errorlevel%
