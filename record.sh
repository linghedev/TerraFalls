#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
duration="${1:-30}"
game="${TML_DIR:-$HOME/Library/Application Support/Steam/steamapps/common/tModLoader}/dotnet/dotnet"
target="$(ps -axo pid=,command= | awk -v exe="$game tModLoader.dll" '{
    pid=$1; sub(/^[[:space:]]*[0-9]+[[:space:]]+/, "")
    if (($0==exe || index($0,exe" ")==1) && $0 !~ / -(server|terrariasteamclient)( |$)/) print pid
}')"
if [[ ! "$target" =~ ^[0-9]+$ ]]; then
    echo '未找到唯一的 tModLoader 客户端。请先启动游戏，录制不会改用桌面。' >&2
    exit 1
fi
mkdir -p obj/record recordings
if [[ ! -x obj/record/game || tools/RecordGame.swift -nt obj/record/game ]]; then
    swiftc -parse-as-library -target "$(uname -m)-apple-macosx15.0" tools/RecordGame.swift -o obj/record/game
fi
exec obj/record/game "$target" "$duration" "$PWD/recordings/40K-$(date +%Y%m%d-%H%M%S).mp4"
