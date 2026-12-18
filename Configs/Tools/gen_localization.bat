@echo off

cd GenLocalization

REM 执行 merge.dll
dotnet net8.0\merge.dll

cd ..

cd GenName
REM 执行 GenName.dll
dotnet net8.0\GenName.dll

cd ..

call gen_client.bat

pause