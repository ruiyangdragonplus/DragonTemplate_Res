@echo off
chcp 65001 > nul
setlocal enabledelayedexpansion

REM 检查Node.js是否可用
where node > nul 2>&1
if %errorlevel% neq 0 (
    echo Error: Node.js is not installed or not in PATH
    echo Please install Node.js from https://nodejs.org/
    exit /b 1
)

REM 检查downloader.js是否存在
if not exist "%~dp0downloader.js" (
    echo Error: downloader.js not found in script directory
    exit /b 1
)

REM 检查config.json是否存在
if not exist "%~dp0config.json" (
    echo Error: config.json not found in script directory
    exit /b 1
)

REM 切换到脚本目录
cd /d "%~dp0"

REM 调用Node.js程序并传递参数
node downloader.js %*

REM 保留Node.js的退出码
exit /b %errorlevel%
