@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Folderlock\Try-Folderlock.ps1"
if errorlevel 1 pause
