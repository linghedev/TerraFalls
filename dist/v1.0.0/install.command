#!/bin/bash
# Local install for macOS. Does not launch tModLoader, edit enabled.json or read saves.
set -euo pipefail
cd "$(dirname "$0")"
fail() { printf '未安装。%s\n' "$*" >&2; exit 1; }
[[ "$#" == 0 ]] || fail "请直接运行 install.command。"
[[ "$(uname -s)" == Darwin ]] || fail "这个安装脚本只支持 macOS。其他系统请手动复制 .tmod 文件。"
file=Warhammer40kMod.tmod
[[ -f "$file" && ! -L "$file" && -s "$file" && -f SHA256SUMS ]] || fail "请保留同目录的 .tmod 和 SHA256SUMS。"
expected="$(awk -v name="$file" '$2==name { print $1 }' SHA256SUMS)"
[[ "$expected" =~ ^[0-9a-f]{64}$ ]] || fail "未找到唯一的校验值。"
digest() { /usr/bin/shasum -a 256 "$1" | awk '{ print $1 }'; }
[[ "$(digest "$file")" == "$expected" ]] || fail "文件校验不通过，请重新解压发行包。"
check_game() {
    if /usr/bin/pgrep -x tModLoader >/dev/null || /usr/bin/pgrep -f '(^|/)dotnet[[:space:]]+([^ ]*/)?tModLoader[.]dll([[:space:]]|$)' >/dev/null; then
        fail "请先保存并退出 tModLoader，停止旧的热更新任务，再运行一次。"
    fi
}
check_game
home="$HOME/Library/Application Support/Terraria/tModLoader"
[[ -d "$home" ]] || fail "尚未找到默认 tModLoader 目录。请先启动一次游戏，或将 .tmod 手动复制到自定义 Mods 目录。"
mods="$home/Mods"
target="$mods/$file"
[[ ! -L "$mods" && ! -L "$target" ]] || fail "检测到自定义链接目录，请核对位置并手动复制。"
[[ ! -e "$target" || -f "$target" ]] || fail "Mods 中存在同名目录。"
mkdir -p "$mods"
if [[ -f "$target" ]] && cmp -s "$file" "$target"; then
    printf '已安装相同版本。请在 tModLoader 的模组管理中启用《泰拉沦陷》。\n'
    exit 0
fi
tmp="$(mktemp "$mods/.Warhammer40kMod.XXXXXXXX")"
trap 'rm -f -- "$tmp"' EXIT
cp "$file" "$tmp"
[[ "$(digest "$tmp")" == "$expected" ]] || fail "临时文件校验失败。"
if [[ -f "$target" ]]; then
    backups="$home/TerraFallsBackups"
    [[ ! -L "$backups" ]] || fail "备份目录是符号链接，请手动备份。"
    mkdir -p "$backups"
    backup="$(mktemp -d "$backups/$(date +%Y%m%d-%H%M%S)-XXXXXXXX")"
    cp -p "$target" "$backup/$file"
    cmp -s "$target" "$backup/$file" || fail "旧版本备份校验失败。"
    printf '旧版已备份至 %s\n' "$backup/$file"
fi
check_game
mv -f "$tmp" "$target"
printf '《泰拉沦陷》已安装到 %s\n' "$target"
printf '在 tModLoader 中启用 Warhammer 40K - Terra Falls，重载模组。进世界后用 /wh40k guide 查看战地手册。\n'
