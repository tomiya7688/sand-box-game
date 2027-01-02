#!/usr/bin/env bash
# 使い方: bash web/build.sh interp|aot  →  web/out/<名前>/wwwroot を静的配信する
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."
mode=${1:-interp}
aot=false; [ "$mode" = aot ] && aot=true
rm -rf "web/out/$mode" web/Wasm/bin web/Wasm/obj
dotnet publish web/Wasm -c Release -p:RunAOTCompilation=$aot -o "web/out/$mode" --nologo
root="web/out/$mode/wwwroot"
cp -r mods/base "$root/mods-tmp"; mkdir -p "$root/mods"; mv "$root/mods-tmp" "$root/mods/base"
(cd "$root/mods" && find . -type f | sed 's|^\./||' | sort | python3 -I -c 'import json,sys; print(json.dumps(sys.stdin.read().splitlines()))') > "$root/mods-manifest.json"
