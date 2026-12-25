#!/usr/bin/env bash
# tools/devkit-boundary-check.sh が見逃していたケースを、違反として検出するかを確かめる。
# 本体のリポジトリを一時コピーし（追跡ファイルは git ls-files の一覧だけを複製）、
# そこへ違反のファイルを 1 つ入れて、検査の終了コードを見る。
set -uo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO="$(cd "$HERE/../.." && pwd)"
CHECK="$REPO/tools/devkit-boundary-check.sh"
fail=0

# 追跡ファイルを一時ディレクトリへ複製し、git リポジトリとしてコミットする。
mkcopy() {
  local d
  d="$(mktemp -d)"
  git -C "$REPO" ls-files -z | tar -C "$REPO" --null -T - -cf - | tar -C "$d" -xf -
  git -C "$d" init -q
  git -C "$d" add -A
  git -C "$d" -c user.email=t@example.invalid -c user.name=t commit -qm init
  echo "$d"
}

# expect 名前 期待終了コード 一時リポジトリ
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

commit_all() {
  git -C "$1" add -A
  git -C "$1" -c user.email=t@example.invalid -c user.name=t commit -qm add
}

# A. 別名の using（コミット済み）を検出する
d="$(mkcopy)"
mkdir -p "$d/src/Godot"
echo 'using Q = SandBox.DevKit.Verification;' > "$d/src/Godot/F.cs"
commit_all "$d"
expect "別名の using（コミット済み）を検出（1）" 1 "$d"

# B. using static を検出する（コミット済み）
d="$(mkcopy)"
mkdir -p "$d/src/Godot"
echo 'using static SandBox.DevKit.Helpers;' > "$d/src/Godot/G.cs"
commit_all "$d"
expect "using static を検出（1）" 1 "$d"

# C. 未追跡ファイルの using SandBox.DevKit を検出する
d="$(mkcopy)"
mkdir -p "$d/src/Godot"
echo 'using SandBox.DevKit;' > "$d/src/Godot/U.cs"
expect "未追跡ファイルの using を検出（1）" 1 "$d"

# D. 未追跡の src/Core による DevKit の ProjectReference を検出する
d="$(mkcopy)"
mkdir -p "$d/src/Core"
echo '<Project><ItemGroup><ProjectReference Include="../../tools/DevKit/DevKit.csproj" /></ItemGroup></Project>' > "$d/src/Core/Extra.targets"
expect "未追跡の ProjectReference（DevKit）を検出（1）" 1 "$d"

# E. OS.GetEnvironment（Godot の環境変数読取り）を検出する（未追跡）
d="$(mkcopy)"
mkdir -p "$d/src/Godot"
echo 'class H { string x = OS.GetEnvironment("HOME"); }' > "$d/src/Godot/H.cs"
expect "OS.GetEnvironment を検出（1）" 1 "$d"

# F. 探索の型名 IGameProbe を検出する（未追跡）
d="$(mkcopy)"
mkdir -p "$d/src/Godot"
echo 'class I { object x = typeof(IGameProbe); }' > "$d/src/Godot/I.cs"
expect "IGameProbe を検出（1）" 1 "$d"

# G. 探索の型名 IImageProbe を検出する（未追跡）
d="$(mkcopy)"
mkdir -p "$d/src/Godot"
echo 'class J { object x = typeof(IImageProbe); }' > "$d/src/Godot/J.cs"
expect "IImageProbe を検出（1）" 1 "$d"

# H. 許可のままであるべきもの: tools/DevKit の中の using は違反にしない（0）
d="$(mkcopy)"
mkdir -p "$d/tools/DevKit"
echo 'using SandBox.DevKit;' > "$d/tools/DevKit/Ok.cs"
commit_all "$d"
expect "tools/DevKit 内の using は許可（0）" 0 "$d"

if [ "$fail" -ne 0 ]; then
  echo "境界の検査の見逃しケース: 失敗"
  exit 1
fi
echo "境界の検査の見逃しケース: すべて合格"
