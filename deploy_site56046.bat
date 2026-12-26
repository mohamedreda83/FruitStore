@echo off
rem The deploy steps live in deploy.ps1. The password is read from secrets\deploy-password.txt.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0deploy.ps1"
pause
