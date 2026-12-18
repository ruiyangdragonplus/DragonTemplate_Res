#!/bin/bash
cd "$(dirname "$0")"
[ -z "$TABLE_TOOLS_PASSWORD" ] && read -s -p "表格工具口令: " TABLE_TOOLS_PASSWORD && export TABLE_TOOLS_PASSWORD && echo
python3 Tools/config.py download
read -p "按回车关闭" _
