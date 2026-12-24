@echo off
cd /d "%~dp0"
powershell -NoProfile -Command "Start-Process powershell -Verb RunAs -WindowStyle Hidden -ArgumentList @('-NoProfile','-File','\"%~dp0Enable-LanAccess.ps1\"') -Wait"
if errorlevel 1 (
  echo Administrator access was not granted. Phone access has not been enabled.
  pause
)
