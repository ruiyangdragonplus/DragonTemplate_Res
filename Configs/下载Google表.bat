@echo off
chcp 65001 >nul
cd /d "%~dp0"
if "%TABLE_TOOLS_PASSWORD%"=="" set /p TABLE_TOOLS_PASSWORD=表格工具口令: 
python Tools\config.py download
pause
