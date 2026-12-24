@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Start-SipDemo.ps1" %*
pause
