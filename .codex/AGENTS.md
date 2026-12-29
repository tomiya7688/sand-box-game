# Codex 向け作業ルール（このリポジトリ）

共通ルールは [`docs/development-rules.md`](../docs/development-rules.md) を参照する。
このファイルには Codex での作業手順・運用ルールのみを閉じ込める。

## 1. 進行と効率

- 「次」と言われたら、優先度の高い独立タスクをまとめて進め、テスト通過・コミット・push まで完了させる。
- 手順やルールに無駄があれば、作業中にその都度調整する。
- Claude 固有の設定（`.claude/` 配下、`haiku`/`sonnet`/`opus` 予算ゲート、`superpowers` プラグイン手順など）には依存しない。

## 2. ブランチ同期

- 常に `local main` と `origin/main` を最新かつ同一に保つ。
- 複数ブランチに作業が散っている場合は、テストが通るものを `main` へマージして `origin/main` に push する。
- PR はユーザーが明示的に頼んだときだけ作る。

## 3. 実装と検証の基準

- 変更は最小・明快に保ち、`docs/development-rules.md` の §3（mod JSON 優先）を守る。
- 実装前に再現テストまたは検証テストを用意し、以下を実行して結果を報告する:
  - `dotnet test tests/Core.Tests`
  - `dotnet build SandBoxGame.csproj --nologo`（警告 0・エラー 0）
  - `dotnet run --project tools/ModCheck -- mods`
- ヘッドレスで確認できない Godot 上の見た目・操作は `未実施（NOT RUN）` と書く。
- 新しいファイル/ディレクトリを追加したら `LICENSE` 別表の分類を確認する。
