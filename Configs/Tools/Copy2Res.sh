#!/bin/bash

#同步配置到美术库

PROJECTNAME=TemplateGame
# 定义要检查的文件夹路径
folder="../../${PROJECTNAME}"

Echo ${folder}

rsync -a --delete ../Output/client/data/ ${folder}/Assets/Config
echo "Sys Success."
