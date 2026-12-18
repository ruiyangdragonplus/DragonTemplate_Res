@echo off
chcp 65001 >nul
cd /d "%~dp0"
python Tools\config.py export
pause
