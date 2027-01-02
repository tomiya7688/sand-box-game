#!/usr/bin/env bash
# デスクトップ向けの出力（#532）。DevKit は入れない（#261）。
# 使い方: GODOT=<Godot 4.3 mono> bash tools/export/export.sh [linux|windows|macos ...]
#   出力先は build/export/<OS>/（OUT で変えられる）。指定が無ければ 3 つとも。
# 必要なもの: Godot 4.3 mono の出力テンプレート、dotnet 8 SDK、python3。
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
GODOT="${GODOT:-/opt/godot/Godot_v4.3-stable_mono_linux_x86_64/Godot_v4.3-stable_mono_linux.x86_64}"
OUT="${OUT:-$ROOT/build/export}"
unset SANDBOX_DEVKIT
[ -x "$GODOT" ] || { echo "Godot がありません（GODOT で指定する）: $GODOT" >&2; exit 2; }
[ "$#" -gt 0 ] || set -- linux windows macos

mkdir -p "$OUT"
OUT="$(cd "$OUT" && pwd)"
# 出力先を Godot の取り込み対象にしない
touch "$OUT/.gdignore"
"$GODOT" --headless --path "$ROOT" --import

# mods と表記を出力物へ入れる。mods は git 管理下のファイルだけ（手元の作りかけを配らない）
add_content() { # 行き先
  local dest="$1"
  git -C "$ROOT" ls-files -z mods LICENSE | (cd "$ROOT" && xargs -0 python3 -I -c '
import shutil,sys,os
for f in sys.argv[2:]:
    t=os.path.join(sys.argv[1],f); os.makedirs(os.path.dirname(t),exist_ok=True); shutil.copyfile(f,t)
' "$dest")
}

add_notices() { # 行き先 runtimeconfig.json のあるフォルダ ランタイムの RID
  local dest="$1" data="$2" rid="$3" ver pack
  "$GODOT" --headless --path "$ROOT" --script tools/export/notices.gd -- "$dest/THIRD-PARTY-NOTICES-Godot.txt"
  ver="$(python3 -I -c 'import json,sys
o=json.load(open(sys.argv[1]))["runtimeOptions"]
print((o.get("includedFrameworks") or [o["framework"]])[0]["version"])' "$data/SandBoxGame.runtimeconfig.json")"
  pack="$(dotnet nuget locals global-packages -l | sed 's/^[^:]*: *//')microsoft.netcore.app.runtime.$rid/$ver"
  cp "$pack/LICENSE.TXT" "$dest/LICENSE-dotnet.txt"
  cp "$pack/THIRD-PARTY-NOTICES.TXT" "$dest/THIRD-PARTY-NOTICES-dotnet.txt"
}

check_output() { # 一覧ファイル
  grep -q 'SandBoxGame\.dll$' "$1" || { echo "出力にゲーム本体がありません" >&2; exit 1; }
  if grep -qi 'devkit' "$1"; then echo "出力に DevKit が入っています（#261）" >&2; exit 1; fi
}

for os in "$@"; do
  dir="$OUT/$os"
  rm -rf "$dir"; mkdir -p "$dir"
  case "$os" in
    linux|windows)
      if [ "$os" = linux ]; then preset=Linux exe=SandBoxGame.x86_64 rid=linux-x64; else preset=Windows exe=SandBoxGame.exe rid=win-x64; fi
      "$GODOT" --headless --path "$ROOT" --export-release "$preset" "$dir/$exe"
      [ -f "$dir/$exe" ] && [ -f "$dir/SandBoxGame.pck" ] || { echo "$preset の出力に失敗しました" >&2; exit 1; }
      rc_file="$(find "$dir" -name SandBoxGame.runtimeconfig.json | head -1)"
      [ -n "$rc_file" ] || { echo "$preset の出力に C# の実行ファイル群がありません" >&2; exit 1; }
      data="$(dirname "$rc_file")"
      add_content "$dir"
      add_notices "$dir" "$data" "$rid"
      find "$dir" -type f > "$OUT/$os.files"
      ;;
    macos)
      zipfile="$dir/SandBoxGame.zip"
      "$GODOT" --headless --path "$ROOT" --export-release macOS "$zipfile"
      [ -f "$zipfile" ] || { echo "macOS の出力に失敗しました" >&2; exit 1; }
      stage="$(mktemp -d)"
      res="$stage/SandBoxGame.app/Contents/Resources"
      add_content "$res"
      unzip -q -j "$zipfile" '*data_SandBoxGame_*arm64/SandBoxGame.runtimeconfig.json' -d "$stage/rc"
      add_notices "$res" "$stage/rc" osx-arm64
      (cd "$stage" && zip -q -r "$zipfile" SandBoxGame.app)
      rm -rf "$stage"
      unzip -Z1 "$zipfile" > "$OUT/$os.files"
      ;;
    *) echo "知らない OS です: $os" >&2; exit 2 ;;
  esac
  check_output "$OUT/$os.files"
  echo "出力しました: $dir"
done
