#!/bin/bash

WORKSPACE=../..
OUTPUT=${WORKSPACE}/Output/client
DLL=${WORKSPACE}/Tools/Luban/Luban.dll
TEMP=${WORKSPACE}/Input/CustomTemplate/LazyLoadActivity
CONFIG=./luban.conf

dotnet ${DLL} \
    -t client \
    -c cs-simple-json \
    -d json \
    --conf ${CONFIG} \
    --customTemplateDir ${TEMP} \
    -x outputCodeDir=${OUTPUT}/codeActivity \
    -x outputDataDir=${OUTPUT}/dataActivity \
    -x codeStyle=csharp-default

echo "**********GeneratingMeta**********"
cd ${WORKSPACE}/Tools/GenMeta/ || exit
bash gen_meta.sh

# echo "**********Copy2Res**********"
# cd ..
# bash Copy2Res.sh