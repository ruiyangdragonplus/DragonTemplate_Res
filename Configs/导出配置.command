#!/bin/bash
cd "$(dirname "$0")"
python3 Tools/config.py export
read -p "按回车关闭" _
