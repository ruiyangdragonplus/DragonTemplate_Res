#!/bin/bash

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
cd $SCRIPT_DIR/GenLocalization
dotnet net8.0/merge.dll

cd $SCRIPT_DIR/GenName
dotnet net8.0/GenName.dll

