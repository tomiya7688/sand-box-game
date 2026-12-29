# Claude Code 向け作業ルール（このリポジトリ）

共通ルールは [`docs/development-rules.md`](../docs/development-rules.md) を参照する。
このファイルは Claude Code 専用の設定（`.claude/` 内）に閉じ込め、他エージェント（Codex 等）のルールと分離する。

## 1. 効率的な進行と並列化

- 「次」と言われたら、独立して進められるタスクをまとめて実装・レビュー・テスト・統合・push まで進める。
- 並列作業は状況に応じて柔軟に組む（無理に 8 件を埋めるための水増し作業はしない）。
- 進行中のサブエージェントを追跡する場合は `.superpowers/inflight.txt` を使う（実際に起動中の行のみ）。
- 計画（`docs/superpowers/plans/*.md`）や独立した複数の Issue は、必要に応じてサブエージェントと個別 worktree（`.claude/worktrees/<名前>`）で進める。
- 同じ作業ツリーで実装者を並列に走らせない。
- 終わった worktree・一時ファイルは、commit 済みか不要であることを確認したうえで削除する。

## 2. サブエージェントのモデル配分

サブエージェントを呼ぶときは `model` を必ず明示する（省略による高価なモデルの継承を防ぐ）。

| 役割 | 使うモデル | 目安 |
|---|---|---|
| 機械的な実装・データ追加・調査・通常のレビュー | `haiku` | 仕様が明確な作業、通常レビュー |
| 複数ファイルで判断が要る実装・設計・計画・修正ラウンド | `sonnet` | haiku で 2 回失敗した場合、設計・判断 |
| 特に複雑な中核設計 | `opus` | 現在停止中（原則使わない） |

- 使用割合の強制は `.claude/settings.json` の PreToolUse フック（`tools/agent-budget/gate.py`）で行う。
- 必要なら説明の先頭に `[plan]` `[design]` `[fix]` `[review-large]`（sonnet）を付ける。

## 3. 台帳と記録

- 計画ごとの作業場所は `.superpowers/sdd/<計画名>/progress.md`（git 管理外）。
- 重要な判断は `Ruling: <決めたこと> — <理由> — <間違っていた場合の費用>` の形で記録する。
- 計画完了後は判断の要約を最終メッセージにまとめ、作業ディレクトリを削除する。

## 4. ブランチと main 同期

- 作業ブランチから `main` へ統合し、`local main` と `origin/main` を常に最新・同一に保つ。
- テストと検査が通り、レビューで重大な指摘がないものは確認を待たず統合・push する（`git push origin <作業ブランチ>:refs/heads/main` または `main` から直接 push）。
- PR はユーザーが明示的に頼んだときだけ作る。

## 5. 検証と見た目の確認

- 実行していないテスト・ビルド・Godot 上の操作や見た目は `未実施（NOT RUN）` と書く。
- 見た目の判断は `tools/visual-check/run.sh` 等で生成した画像を実際に開いて確認してから書く。
- 機能一覧・ライセンス・ModCheck などの共通基準は `docs/development-rules.md` に従う。
