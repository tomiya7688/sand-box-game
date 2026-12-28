#!/usr/bin/env python3
"""並列作業の目安（8件）を、ターンの終了時に確かめる。

数えるもの: この会話の記録（Stop フックの transcript_path）にある、
バックグラウンドで起動した Agent のうち、完了の通知（<task-notification>）がまだ
届いていないもの。進行中の数を手で書くファイルは使わない（記録が唯一の入力）。

- 進行中 < 8 で候補（.superpowers/backlog.md の「- [ ]」）が残っていれば終了コード 2。
- 候補が無いときも 8 件未満なら、候補を探して backlog に足すよう促して止める。
- stop_hook_active が真（一度止めた後の再試行）のときは、警告だけで通す。
"""
import json
import os
import re
import subprocess
import sys

TARGET = 8
AGENT_ID = re.compile(r"agentId:\s*([0-9a-f]{8,})")
TASK_ID = re.compile(r"<task-id>\s*([0-9a-zA-Z]+)\s*</task-id>")
STATUS = re.compile(r"<status>\s*(\w+)\s*</status>")


def project_dir() -> str:
    """本体のリポジトリの直下。CLAUDE_PROJECT_DIR が無いときは git の共通ディレクトリから求める。

    worktree（.claude/worktrees/<名前>）の中で動くと、cwd の .superpowers は空なので、
    共通ディレクトリ（本体の .git）の親を使う。
    """
    env = os.environ.get("CLAUDE_PROJECT_DIR")
    if env:
        return env
    try:
        out = subprocess.run(["git", "rev-parse", "--git-common-dir"],
                             capture_output=True, text=True, check=True).stdout.strip()
    except (OSError, subprocess.CalledProcessError):
        return os.getcwd()
    return os.path.dirname(os.path.abspath(out))


def read_backlog(root: str) -> list[str]:
    path = os.path.join(root, ".superpowers", "backlog.md")
    if not os.path.exists(path):
        return []
    with open(path, encoding="utf-8") as f:
        return [line.strip() for line in f if line.strip().startswith("- [ ]")]


def _strings(node):
    """JSON の中の文字列を全部取り出す（完了通知の記録の形に依らないため）。"""
    if isinstance(node, str):
        yield node
    elif isinstance(node, dict):
        for v in node.values():
            yield from _strings(v)
    elif isinstance(node, list):
        for v in node:
            yield from _strings(v)


def running_background_agents(transcript: str) -> int:
    """起動した（run_in_background の）Agent のうち、完了通知が無いものを数える。"""
    if not transcript or not os.path.exists(transcript):
        return 0
    pending_calls: set[str] = set()   # 起動の tool_use id
    launched: set[str] = set()        # agentId
    finished: set[str] = set()        # 完了通知の task-id
    with open(transcript, encoding="utf-8") as f:
        for raw in f:
            try:
                rec = json.loads(raw)
            except ValueError:
                continue
            for text in _strings(rec):
                if "<task-notification>" in text:
                    t = TASK_ID.search(text)
                    s = STATUS.search(text)
                    if t and s and s.group(1) in ("completed", "failed", "killed"):
                        finished.add(t.group(1))
            msg = rec.get("message") or {}
            content = msg.get("content")
            if not isinstance(content, list):
                continue
            for block in content:
                if not isinstance(block, dict):
                    continue
                if block.get("type") == "tool_use" and block.get("name") == "Agent":
                    if (block.get("input") or {}).get("run_in_background"):
                        pending_calls.add(block.get("id", ""))
                elif block.get("type") == "tool_result" and block.get("tool_use_id") in pending_calls:
                    text = json.dumps(block.get("content"), ensure_ascii=False)
                    m = AGENT_ID.search(text)
                    if m:
                        launched.add(m.group(1))
                    pending_calls.discard(block.get("tool_use_id"))
    return len(launched - finished)


def main() -> int:
    root = project_dir()
    stop_active = False
    transcript = ""
    try:
        payload = json.load(sys.stdin)
        stop_active = bool(payload.get("stop_hook_active"))
        transcript = payload.get("transcript_path") or ""
    except Exception:
        pass

    active = running_background_agents(transcript)
    if active >= TARGET:
        print(f"並列: {active}/{TARGET} 件（目安を満たす）")
        return 0

    need = TARGET - active
    cands = read_backlog(root)
    if cands:
        msg = (f"並列: {active}/{TARGET} 件。あと {need} 件を出す必要がある。"
               "候補（.superpowers/backlog.md の「- [ ]」）から選んで、"
               "バックグラウンドの Agent として並列に出すこと。"
               "変更を伴う作業は、作業ごとに worktree（git worktree add --detach .claude/worktrees/<名前> origin/main）で行う。"
               "worktree の作成は常に許可されている（CLAUDE.md 第 1 節）。許可を求めない。\n"
               + "\n".join(cands[:need + 4]))
    else:
        msg = (f"並列: {active}/{TARGET} 件。候補が無い。"
               "設計、バグ探し、既存ゲームとの比較、機能案、ブロックの種類と見た目を探し、"
               f"backlog.md に「- [ ]」で足してから、{need} 件を出すこと。"
               "変更を伴う作業は worktree で行う（作成は常に許可。CLAUDE.md 第 1 節）。")

    if stop_active:
        print(msg + "\n（再試行のため、今回は止めずに通す。次の作業で必ず満たすこと）",
              file=sys.stderr)
        return 0
    print(msg, file=sys.stderr)
    return 2


if __name__ == "__main__":
    sys.exit(main())
