set WORKSPACE=..
set OUTPUT=%WORKSPACE%\Output\server
set CONFIG=%WORKSPACE%\Input\luban.conf
set DLL=%WORKSPACE%\Tools\Luban\Luban.dll

dotnet %DLL% ^
    -t server ^
    -c go-json ^
    -d json ^
    --conf %CONFIG% ^
    -x outputCodeDir=%OUTPUT%\code ^
    -x outputDataDir=%OUTPUT%\data ^
    -x codeStyle=go-default ^
    -x lubanGoModule=$WORKSPACE\Tools\luban