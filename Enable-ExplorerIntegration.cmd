@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Packaging\Enable-ExplorerIntegration.ps1"
if errorlevel 1 pause
