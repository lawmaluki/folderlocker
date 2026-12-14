@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Folderlock\Install-ExplorerIntegration.ps1"
if errorlevel 1 pause
