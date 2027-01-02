#!/usr/bin/env python3
"""tools/agent-budget/gate.py（サブエージェントの予算ゲート）の試験（#184）。

フックと同じように、標準入力に JSON を渡して子プロセスとして動かす。
台帳（.superpowers/agent-budget.log）は一時フォルダに作り、本体のリポジトリは触らない。
終了コード: 0 = 合格、1 = 失敗（unittest の慣例どおり）。
"""
import json
import os
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
GATE = os.path.join(HERE, "..", "..", "tools", "agent-budget", "gate.py")


class GateTest(unittest.TestCase):
    def setUp(self):
        self.root = tempfile.mkdtemp()

    def tearDown(self):
        import shutil
        shutil.rmtree(self.root, ignore_errors=True)

    def seed_log(self, haiku: int, sonnet: int = 0):
        d = os.path.join(self.root, ".superpowers")
        os.makedirs(d, exist_ok=True)
        with open(os.path.join(d, "agent-budget.log"), "w", encoding="utf-8") as f:
            for _ in range(haiku):
                f.write("2026-01-01T00:00:00Z haiku x\n")
            for _ in range(sonnet):
                f.write("2026-01-01T00:00:00Z sonnet x\n")

    def run_gate(self, stdin_text: str):
        env = dict(os.environ, CLAUDE_PROJECT_DIR=self.root)
        p = subprocess.run(
            [sys.executable, "-I", GATE],
            input=stdin_text, capture_output=True, text=True, env=env,
        )
        return p.returncode, p.stderr

    def call(self, model: str, description: str = "作業"):
        payload = {"tool_name": "Agent", "tool_input": {"model": model, "description": description}}
        return self.run_gate(json.dumps(payload))

    def test_haiku_is_always_allowed(self):
        rc, err = self.call("haiku")
        self.assertEqual(rc, 0, err)

    def test_full_haiku_model_id_is_allowed(self):
        # 完全な ID（claude-haiku-5-5）でも、haiku として扱う（#184: 拒否されていた）
        rc, err = self.call("claude-haiku-5-5")
        self.assertEqual(rc, 0, err)

    def test_full_sonnet_model_id_is_counted_as_sonnet(self):
        # 10 件の haiku の後、完全な ID の sonnet は 1 件目だけ通り、2 件目は上限（10%）で止まる
        self.seed_log(haiku=10)
        rc1, err1 = self.call("claude-sonnet-5-6", "普通の作業")
        self.assertEqual(rc1, 0, err1)
        rc2, err2 = self.call("claude-sonnet-5-6", "普通の作業")
        self.assertEqual(rc2, 2, "2 件目の sonnet は上限で拒否されるはず: " + err2)

    def test_sanctioned_prefix_bypasses_the_cap_for_sonnet(self):
        self.seed_log(haiku=10, sonnet=5)
        rc, err = self.call("sonnet", "[plan] 計画の作成")
        self.assertEqual(rc, 0, err)

    def test_opus_is_refused_even_with_prefix(self):
        rc, err = self.call("claude-opus-5-6", "[design] 設計")
        self.assertEqual(rc, 2, err)

    def test_unknown_model_is_refused(self):
        rc, err = self.call("gpt-5")
        self.assertEqual(rc, 2, err)

    def test_missing_model_is_refused(self):
        # モデルの指定が無いと、継承で最も高価なモデルになる。止める（#494）
        rc, err = self.run_gate(json.dumps({"tool_input": {"description": "作業"}}))
        self.assertEqual(rc, 2, err)
        self.assertNotIn("Traceback", err)

    def test_full_opus_id_is_refused_without_crash(self):
        rc, err = self.call("claude-opus-5-6")
        self.assertEqual(rc, 2, err)
        self.assertNotIn("Traceback", err)

    def test_missing_ledger_warns_and_still_counts_from_zero(self):
        # 台帳が無いと、sonnet / opus の上限の判定が 0 件から始まる。黙って始めず、警告を出す（#494）
        rc, err = self.call("sonnet", "[fix] 修正")
        self.assertEqual(rc, 0, err)
        self.assertIn("台帳", err)
        self.assertTrue(os.path.exists(os.path.join(self.root, ".superpowers", "agent-budget.log")))

    def test_existing_ledger_emits_no_warning(self):
        self.seed_log(haiku=1)
        rc, err = self.call("haiku")
        self.assertEqual(rc, 0, err)
        self.assertNotIn("台帳", err)

    def test_non_object_json_does_not_crash(self):
        # 入力が JSON として正しくてもオブジェクトでないとき、例外で落ちず 0（作業を止めない既定）
        rc, err = self.run_gate("[1]")
        self.assertEqual(rc, 0, err)
        self.assertNotIn("Traceback", err)

    def test_non_object_tool_input_does_not_crash(self):
        rc, err = self.run_gate(json.dumps({"tool_input": 5}))
        self.assertEqual(rc, 0, err)
        self.assertNotIn("Traceback", err)


if __name__ == "__main__":
    unittest.main()
