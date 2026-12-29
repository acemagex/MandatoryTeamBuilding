@echo off
rem A double-click ends the test run of ours that is under way in the game, also a hidden one, and nothing more of it starts.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0test\game-run.ps1" -End %*
ping -n 8 127.0.0.1 >nul
