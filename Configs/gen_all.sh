#!/bin/bash
SCRIPT_DIR="$0"
SCRIPT_DIR=${SCRIPT_DIR%/*}
cd $SCRIPT_DIR

# 检查是否安装了 dotnet
if ! command -v dotnet &> /dev/null; then
    echo ".NET未安装，前往 https://dotnet.microsoft.com/zh-cn/download 下载安装后再试。"
    exit 0
fi

# 获取当前版本
VERSION=$(dotnet --version)

# 判断是否为 8.0
echo "当前.NET版本为 $VERSION"
if [[ ${VERSION:0:3} != "8.0" ]]; then
    echo "当前版本不是 8.0，前往 https://dotnet.microsoft.com/zh-cn/download 下载安装后再试。"
    exit 0
fi

echo "**********CopyExcel**********"
cd Tools/CopyExcel/ || exit
bash copy_excel.sh
cd ../..

cd Tools/ || exit
bash gen_localization.sh
#bash gen_server.sh
bash gen_client.sh
#cd ../Input/Defines_Activity/
#bash gen_client.sh
#cd ../..

# 执行配置表转换
#bash transform_segment.sh