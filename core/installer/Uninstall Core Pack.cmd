@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0install-core.ps1" -Uninstall %*
pause
