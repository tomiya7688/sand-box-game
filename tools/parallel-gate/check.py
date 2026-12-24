#!/usr/bin/env python3
"""並列作業の目安（8件）を、ターンの終了時に確かめる。

- 進行中の作業は .superpowers/inflight.txt に 1 行ずつ書く（git 管理外）。
    書式: 状態 | 作業の名前 | 内容
    状態は 進行中 か 保留（保留は理由を内容に書く）か 完了（数えない）。
- 候補は .superpowers/backlog.md の「- [ ]」の行。
- 進行中 + 保留 が 8 件未満で、候補が残っていれば終了コード 2（終了を止める）。
- 候補が無いときも 8 件未満なら、候補を探して backlog に足すよう促して止める。
- stop_hook_active が真（一度止めた後の再試行）のときは、警告だけで通す（無限に止めない）。
"""
import json
import os
import sys

TARGET = 8


def project_dir() -> str:
    return os.environ.get("CLAUDE_PROJECT_DIR") or os.getcwd()


def read_lines(path: str) -> list[str]:
    if not os.path.exists(path):
        return []
    with open(path, encoding="utf-8") as f:
        return [line.rstrip("\n") for line in f]


def count_active(lines: list[str]) -> int:
    active = 0
    for line in lines:
        parts = [p.strip() for p in line.split("|")]
        if len(parts) >= 2 and parts[0] in ("進行中", "保留"):
            active += 1
    return active


def open_candidates(lines: list[str]) -> list[str]:
    return [line.strip() for line in lines if line.strip().startswith("- [ ]")]


def main() -> int:
    root = project_dir()
    stop_active = False
    try:
        payload = json.load(sys.stdin)
        stop_active = bool(payload.get("stop_hook_active"))
    except Exception:
        pass

    inflight = read_lines(os.path.join(root, ".superpowers", "inflight.txt"))
    backlog = read_lines(os.path.join(root, ".superpowers", "backlog.md"))
    active = count_active(inflight)
    if active >= TARGET:
        print(f"並列: {active}/{TARGET} 件（目安を満たす）")
        return 0

    need = TARGET - active
    cands = open_candidates(backlog)
    if cands:
        msg = (f"並列: {active}/{TARGET} 件。あと {need} 件を出す必要がある。"
               "候補（.superpowers/backlog.md の「- [ ]」）から選んで、"
               "実装サブエージェントか調査を並列に出し、"
               ".superpowers/inflight.txt に「進行中」の行を足すこと。\n"
               + "\n".join(cands[:need + 4]))
    else:
        msg = (f"並列: {active}/{TARGET} 件。候補が無い。"
               "設計、バグ探し、既存ゲームとの比較、機能案、ブロックの種類と見た目を探し、"
               f"backlog.md に「- [ ]」で足してから、{need} 件を出すこと。")

    if stop_active:
        print(msg + "\n（再試行のため、今回は止めずに通す。次の作業で必ず満たすこと）",
              file=sys.stderr)
        return 0
    print(msg, file=sys.stderr)
    return 2


if __name__ == "__main__":
    sys.exit(main())
