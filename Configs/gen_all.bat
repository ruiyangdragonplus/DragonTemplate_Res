

@echo off
setlocal
set ScriptDir=%~dp0
cd %ScriptDir%

REM 检查是否安装了dotnet
dotnet --version >nul 2>&1
if %ERRORLEVEL% neq 0 (
    echo .NET未安装，前往 https://dotnet.microsoft.com/zh-cn/download 下载安装后再试。
    exit
)

REM 获取当前版本
set VERSION=
for /f "tokens=* delims=" %%a in ('dotnet --version') do set VERSION=%%a

REM 判断是否为 8.0
echo 当前.NET版本为 %VERSION%
if %VERSION:~0,3% neq 8.0 (
    echo 当前版本不是 8.0，前往 https://dotnet.microsoft.com/zh-cn/download 下载安装后再试。
    exit
)

:end

cd Tools

call gen_server.bat
call gen_localization.bat
call gen_editor.bat

pasue