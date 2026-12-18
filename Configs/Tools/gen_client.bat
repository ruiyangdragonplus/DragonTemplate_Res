set WORKSPACE=..
set OUTPUT=%WORKSPACE%\Output\client
set CONFIG=%WORKSPACE%\Input\luban.conf
set DLL=%WORKSPACE%\Tools\Luban\Luban.dll
set TEMP=%WORKSPACE%\Input\CustomTemplate\LazyLoad


dotnet %DLL% ^
    -t client ^
    -c cs-simple-json ^
    -d json ^
    --conf %CONFIG% ^
    --customTemplateDir %TEMP% ^
    -x outputCodeDir=%OUTPUT%\code ^
    -x outputDataDir=%OUTPUT%\data ^
    -x codeStyle=csharp-default

call copy_config_2_res.bat