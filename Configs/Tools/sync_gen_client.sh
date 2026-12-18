#!/bin/bash

bash ./GoogleSheet2Excel/download_excel.sh "$@"

if [ "$#" -eq 0 ]; then
    exit 1
fi

bash gen_client.sh