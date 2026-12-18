@echo off

call ./GoogleSheet2Excel/download_excel.bat %*

if "%~1"=="" (
    exit /b 1
)

REM 合并多语言表
cd GenLocalization
dotnet net8.0\merge.dll
cd ..

REM 生成名字表
cd GenName
dotnet net8.0\GenName.dll
cd ..

call gen_client.bat