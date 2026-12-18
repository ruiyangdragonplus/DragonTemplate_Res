#!/bin/bash

# 获取脚本所在目录的绝对路径
script_path=$(cd "$(dirname "$0")" && pwd)

# 检查Node.js是否可用
if ! command -v node &> /dev/null; then
    echo "Error: Node.js is not installed or not in PATH"
    echo "Please install Node.js from https://nodejs.org/"
    exit 1
fi

# 检查downloader.js是否存在
if [[ ! -f "$script_path/downloader.js" ]]; then
    echo "Error: downloader.js not found in script directory"
    exit 1
fi

# 检查config.json是否存在
if [[ ! -f "$script_path/config.json" ]]; then
    echo "Error: config.json not found in script directory"
    exit 1
fi

# 切换到脚本目录并调用Node.js程序
cd "$script_path"
node downloader.js "$@"

# 保留Node.js的退出码
exit $?
