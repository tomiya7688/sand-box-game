#!/usr/bin/env bash
# DevKit（開発者ツール）が出荷ビルド（SandBoxGame.csproj の既定）に入らないことを確かめる（#261）。
# 開発用の取り込みは環境変数 SANDBOX_DEVKIT=1 のときだけ。評価だけ行い（-getItem）、ビルドはしない。
# 使い方: bash tests/tools/devkit-shipping-test.sh   終了コード: 0 合格 / 1 不合格 / 2 実行できない
set -uo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
cd "$ROOT" || exit 2
command -v dotnet >/dev/null || { echo "dotnet が必要です" >&2; exit 2; }
fail=0

# 項目（Compile / ProjectReference）の一覧を JSON で取り出し、DevKit を含む項目の数を数える
items() { # 項目名 [環境変数の割当...]
  local kind="$1"; shift
  env -u SANDBOX_DEVKIT "$@" dotnet msbuild SandBoxGame.csproj -nologo -getItem:"$kind" 2>/dev/null \
    | python3 -I -c 'import sys,json
d=json.load(sys.stdin)
for i in d["Items"].get(sys.argv[1], []): print(i["Identity"])' "$kind"
}

check() { # 名前 期待（0 = 含まない / 1 = 含む） 件数
  local name="$1" want="$2" n="$3"
  if [ -z "$n" ] && [ "$n" != 0 ]; then echo "FAIL: $name（評価できなかった）"; fail=1; return; fi
  if { [ "$want" = 0 ] && [ "$n" -eq 0 ]; } || { [ "$want" = 1 ] && [ "$n" -gt 0 ]; }; then
    echo "ok: $name（DevKit の項目 $n 件）"
  else
    echo "FAIL: $name（期待: $([ "$want" = 0 ] && echo 含まない || echo 含む)、実際の DevKit 項目 $n 件）"; fail=1
  fi
}

# 1. 既定（環境変数なし）: コンパイル対象に tools/DevKit が入らない
n="$(items Compile | grep -c 'tools/DevKit' || true)"
check "既定のコンパイル対象に DevKit が入らない" 0 "$n"

# 2. 既定: DevKit のプロジェクト参照が無い（DevKit.dll が出荷物に入らない）
n="$(items ProjectReference | grep -c 'DevKit' || true)"
check "既定の参照に DevKit.csproj が無い" 0 "$n"

# 3. 開発用（SANDBOX_DEVKIT=1）: DevKit の起動口が取り込まれる（visual-check が使う経路が消えていない）
n="$(items Compile SANDBOX_DEVKIT=1 | grep -c 'tools/DevKit/Godot/DevEntry.cs' || true)"
check "SANDBOX_DEVKIT=1 なら DevEntry.cs が入る" 1 "$n"

# 4. 開発用（SANDBOX_DEVKIT=1）: DevKit のプロジェクト参照が入る
n="$(items ProjectReference SANDBOX_DEVKIT=1 | grep -c 'DevKit' || true)"
check "SANDBOX_DEVKIT=1 なら DevKit.csproj を参照する" 1 "$n"

if [ "$fail" -eq 0 ]; then echo "DevKit の出荷除外の試験: すべて合格"; else echo "DevKit の出荷除外の試験: 不合格あり"; fi
exit "$fail"
