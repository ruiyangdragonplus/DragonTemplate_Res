@echo off 

set PROJECTNAME=TemplateGame
 
:: 定义基础路径变量 
set "basePath=..\.."
set "targetFolder=%basePath%\%PROJECTNAME%"

 
echo 最终资源路径：%targetFolder%
 
:: 使用robocopy实现同步（需要Windows Vista+）
robocopy "..\Output\client\data" "%targetFolder%\Assets\Config" /MIR /NP /R:3 /W:5 
 
echo Sys Success.
endlocal