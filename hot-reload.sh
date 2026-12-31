#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
export TML_DIR="${TML_DIR:-$HOME/Library/Application Support/Steam/steamapps/common/tModLoader}"
if pgrep -f '(^|/)dotnet .*tModLoader[.]dll( |$)' >/dev/null; then
    echo "tModLoader 正在运行。若已开启监听，直接保存 C# 文件即可。否则请先保存并退出游戏。"
    exit 1
fi
./build.sh
export WH40KWatch=true BuildMod=false
export tMLSteamPath="$TML_DIR/"
native="$TML_DIR/Libraries/Native/OSX"
export DYLD_FALLBACK_LIBRARY_PATH="$PWD/.native-shims:$native:/usr/local/lib:/usr/lib"
export VK_ICD_FILENAMES="$native/MoltenVK_icd.json"
export SteamAppId=1281930
dotnet_bin=$(python3 -c 'import os,shutil; p=os.path.realpath(shutil.which("dotnet")); b=os.path.normpath(os.path.join(os.path.dirname(p),"../libexec/dotnet")); print(b if os.path.isfile(b) else p)')
# Keep the project in the working directory for watch's fallback rebuilds.
cd Warhammer40kMod
exec "$dotnet_bin" watch run --no-launch-profile
