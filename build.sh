#!/usr/bin/env bash
set -e
cd "$(dirname "$0")"
command -v dotnet >/dev/null || { echo "Install the .NET 8 SDK: https://dotnet.microsoft.com/download/dotnet/8.0"; exit 1; }
dotnet build -c Release
echo "Done. In r2modman: Settings > Import local mod > pick the zip in ./dist"
