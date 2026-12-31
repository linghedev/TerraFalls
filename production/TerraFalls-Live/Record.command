#!/bin/zsh
# Run inside this project. Save a new raw capture in a disposable tML profile.
set -eu
cd "${0:A:h}"
export PATH="$PWD/../../obj/lastplank/bin:$PATH"
unset STRIDE REUSE
python=/Users/linghe/miniconda3/bin/python3
[[ -x "$python" ]] || python=python3
name="live$(date +%Y%m%d%H%M%S)"
echo "将单独启动 tModLoader 试拍。录制时需要约 10 GB 可用空间。"
"$python" live.py "$name" 330 1409
# Keep different takes separate and leave the reviewed movie intact.
mkdir -p "takes/$name"
swift Title.swift
for src in finish.py audio.py player.py Title.swift type.png; do cp "$src" "takes/$name/"; done
cp "$name.path" "takes/$name/"
export LIVE_BASE="$PWD"
cd "takes/$name"
"$python" finish.py "$name"
"$python" player.py
ffmpeg -v error -i TerraFalls-Deluge.mp4 -f null -
"$python" -c 'from pathlib import Path
import sys
p=Path(Path(sys.argv[1]+".path").read_text()).resolve()
if p.parent==Path("../../../../obj/lastplank/obj").resolve() and p.name.startswith("rehearsal-"):
 (p/"shot.rgba").unlink()' "$name"
echo "录制完成　$PWD/TerraFalls-Deluge.mp4"

