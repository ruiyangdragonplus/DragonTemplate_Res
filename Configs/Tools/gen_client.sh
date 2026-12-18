#!/bin/bash

WORKSPACE=..
OUTPUT=${WORKSPACE}/Output/client
CONFIG=${WORKSPACE}/Input/luban.conf
DLL=${WORKSPACE}/Tools/Luban/Luban.dll
TEMP=${WORKSPACE}/Input/CustomTemplate/LazyLoad

dotnet ${DLL} \
    -t client \
    -c cs-simple-json \
    -d json \
    --conf ${CONFIG} \
    --customTemplateDir ${TEMP} \
    -x outputCodeDir=${OUTPUT}/code \
    -x outputDataDir=${OUTPUT}/data \
    -x codeStyle=csharp-default

# echo "**********GeneratingMeta**********"
# cd GenMeta/ || exit
# bash gen_meta.sh

echo "**********Copy2Res**********"
bash ./Copy2Res.sh