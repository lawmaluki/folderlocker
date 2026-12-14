@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Packaging\Build-Installer.ps1" %*
if errorlevel 1 pause
