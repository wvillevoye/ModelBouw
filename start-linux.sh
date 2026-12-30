#!/bin/bash
cd "$(dirname "$0")" || exit 1
command -v dotnet >/dev/null || { echo "Installeer eerst de .NET 10 SDK."; read -r; exit 1; }
(sleep 12; xdg-open http://localhost:8080) &
dotnet run --project Treinbaan
