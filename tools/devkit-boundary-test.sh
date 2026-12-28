#!/usr/bin/env bash
# tools/devkit-boundary-check.sh の検査が、違反を実際に検出するかを確かめる。
# 一時的な git リポジトリに違反を入れて、終了コードを見る。
set -uo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
CHECK="$HERE/devkit-boundary-check.sh"
fail=0

mkrepo() {
  local d
  d="$(mktemp -d)"
  git -C "$d" init -q
  mkdir -p "$d/src/Core" "$d/src/Godot" "$d/tools/DevKit"
  echo 'namespace SandBox.Core { class A { } }' > "$d/src/Core/A.cs"
  git -C "$d" add -A
  git -C "$d" -c user.email=t@example.invalid -c user.name=t commit -qm init
  echo "$d"
}

expect() {
  local name="$1" want="$2" dir="$3" got out
  out="$(bash "$CHECK" "$dir" 2>&1)"
  got=$?
  if [ "$got" -ne "$want" ]; then
    echo "FAIL: $name (期待 $want、実際 $got)"
    echo "$out" | sed 's/^/    /'
    fail=1
  else
    echo "ok: $name"
  fi
  rm -rf "$dir"
}

# 1. 違反のない状態は 0
d="$(mkrepo)"
expect "違反なしは 0" 0 "$d"

# 2. 追跡されていない新規ファイルの、環境変数の読取りを検出する
d="$(mkrepo)"
echo 'class B { string x = System.Environment.GetEnvironmentVariable("X"); }' > "$d/src/Godot/B.cs"
expect "未追跡ファイルの GetEnvironmentVariable を検出（1）" 1 "$d"

# 3. 追跡されていない新規ファイルに、DevKit の型名があれば検出する
d="$(mkrepo)"
echo 'class C { object x = typeof(VisualCheckHarness); }' > "$d/src/Godot/C.cs"
expect "未追跡ファイルの DevKit 型名を検出（1）" 1 "$d"

# 4. src/ で、コマンドライン引数の読取り（GetCommandLineArgs など）を検出する
d="$(mkrepo)"
echo 'class D { string[] a = System.Environment.GetCommandLineArgs(); }' > "$d/src/Godot/D.cs"
git -C "$d" add -A
git -C "$d" -c user.email=t@example.invalid -c user.name=t commit -qm d
expect "GetCommandLineArgs を検出（1）" 1 "$d"

# 5. DevKit 型名の検出は、Scenario 系の名前も対象にする
d="$(mkrepo)"
echo 'class E { object x = typeof(ScenarioJson); }' > "$d/src/Godot/E.cs"
expect "ScenarioJson を検出（1）" 1 "$d"

# 6. 検査対象のパス（src/）が無いときは「違反なし」にせず、実行できないとして 2 で止まる
d="$(mkrepo)"
rm -rf "$d/src"
expect "src/ が無いときは 2（違反なしで通さない）" 2 "$d"

if [ "$fail" -ne 0 ]; then
  echo "境界の検査の試験: 失敗"
  exit 1
fi
echo "境界の検査の試験: すべて合格"
