#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "$0")" && pwd)"
MOD_DIR="$ROOT_DIR/Warhammer40kMod"
TML_DIR="${TML_DIR:-$HOME/Library/Application Support/Steam/steamapps/common/tModLoader}"

echo "[1/2] Compiling C# assembly..."
dotnet build "$MOD_DIR/Warhammer40kMod.csproj" -p:BuildMod=false

echo "[2/2] Packaging Warhammer40kMod.tmod..."
if [[ "$(uname -s)" == "Darwin" ]]; then
    LIB_DIR="$TML_DIR/Libraries/Native/OSX"
    SHIM_DIR="$ROOT_DIR/.native-shims"
    mkdir -p "$SHIM_DIR"
    ln -sf "$LIB_DIR/libFNA3D.0.dylib" "$SHIM_DIR/libFNA3D.dylib"
    ln -sf "$LIB_DIR/libFAudio.0.dylib" "$SHIM_DIR/libFAudio.dylib"
    ln -sf "$LIB_DIR/libSDL2-2.0.0.dylib" "$SHIM_DIR/libSDL2.dylib"
    ln -sf "$LIB_DIR/libFNA3D.0.dylib" "$SHIM_DIR/libFNA3D.0.dylib"
    ln -sf "$LIB_DIR/libFAudio.0.dylib" "$SHIM_DIR/libFAudio.0.dylib"
    ln -sf "$LIB_DIR/libSDL2-2.0.0.dylib" "$SHIM_DIR/libSDL2-2.0.0.dylib"
    ln -sf "$LIB_DIR/libMoltenVK.dylib" "$SHIM_DIR/libMoltenVK.dylib"
    ln -sf "$LIB_DIR/libvulkan.1.dylib" "$SHIM_DIR/libvulkan.1.dylib"

    DOTNET_BIN="$(python3 -c 'import os, shutil; p = os.path.realpath(shutil.which("dotnet")); libexec = os.path.normpath(os.path.join(os.path.dirname(p), "..", "libexec", "dotnet")); print(libexec if os.path.isfile(libexec) else p)')"
    (
        cd "$TML_DIR"
        DYLD_FALLBACK_LIBRARY_PATH="$SHIM_DIR:$LIB_DIR" \
            "$DOTNET_BIN" tModLoader.dll -server -build "$MOD_DIR/" \
            -eac "$MOD_DIR/bin/Debug/net8.0/Warhammer40kMod.dll" \
            -define "TRACE;JETBRAINS_ANNOTATIONS;TML_2026_10;DEBUG;NET;NET8_0;NETCOREAPP" \
            -unsafe false
    )
else
    dotnet build "$MOD_DIR/Warhammer40kMod.csproj"
fi

echo "Done! Mod output: $HOME/Library/Application Support/Terraria/tModLoader/Mods/Warhammer40kMod.tmod"
