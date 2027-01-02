#!/usr/bin/env bash
# 6 チェックをまとめて実行する（失敗した項目だけ末尾の出力を出す）。使い方: bash .claude/check.sh
cd "$(dirname "${BASH_SOURCE[0]}")/.." || exit 2
fail=0
r(){ n=$1; shift; out=$("$@" 2>&1 </dev/null); rc=$?; echo "$n rc=$rc"; [ $rc = 0 ] || { fail=1; echo "$out" | tail -20; }; }
r build env SANDBOX_DEVKIT=1 dotnet build SandBoxGame.csproj --no-incremental --nologo -warnaserror
r test dotnet test tests/Core.Tests --nologo -v q
r modcheck dotnet run --project tools/ModCheck -- mods
r license bash tools/license-check/check.sh
r boundary bash tools/devkit-boundary-check.sh
r features python3 -I tools/feature-checklist/check.py
exit $fail
