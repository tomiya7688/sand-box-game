# 開発ルール（エージェント共通）

このファイルは、どの AI エージェント・人間が作業しても共通して守るリポジトリのルールをまとめる。
ツール固有のルールは以下に閉じ込める:

- Claude Code 固有: `.claude/CLAUDE.md`・`.claude/settings.json`
- Codex 固有: `.codex/AGENTS.md`

## 1. 効率的な開発の基本方針

- 「次」と言われたら、1 タスクずつ確認で止まらず、安全に進められる範囲をまとめて実装・テスト・コミット・push まで進める。
- 小さな設計・手順の判断は自分で行い、必要ならルールや仕組みそのものもその都度見直す。
- 確認できていない項目（Godot エディタ上の見た目・操作・アニメーションなど）は、推測で確認済みとせず `未実施（NOT RUN）` と明記する。
- 既知の不具合を見つけたら、再現テストを先に書いて直し、テスト結果を確認する。規模が大きいもの・設計判断が必要なものは GitHub Issue に記録する。

## 2. ブランチと main の常時同期

- 作業ブランチは原則 `main` を使う（個別ブランチで作業した場合も、検証通過後は速やかに `main` へマージする）。
- コミットしたら `local main` と `origin/main` が常に同じ最新コミットになるよう `git push origin main` する。
- PR はユーザーが明示的に依頼したときだけ作る。

## 3. アーキテクチャ原則（§8b: mod JSON 優先）

- ブロックとアイテムは mod の JSON（`mods/<名前空間>/blocks|items|behaviors|recipes|...`）で追加する。`mods/base` も特別扱いしない。
- エンジン（`src/`）に特定ブロック ID の個別処理を書かない。
- 新機能が JSON で書けない場合は、どの mod からも使える一般的な仕組み（効果・状態・信号・条件）を 1 つ追加する。

## 4. 普通の機能の抜け漏れ管理

- サンドボックスゲームの一般的な機能一覧は `docs/superpowers/features/sandbox-common-features.md` で管理する。
- 状態は `未調査` / `実装済` / `未実装 #N` / `対象外: 理由` のいずれかにする。

## 5. 品質・検証・ライセンス

- テスト: `dotnet test tests/Core.Tests`
- ビルド: `dotnet build SandBoxGame.csproj --nologo`（警告 0・エラー 0 を維持）
- MOD 検査: `dotnet run --project tools/ModCheck -- mods`
- デスクトップ向けの出力: `bash tools/export/export.sh [linux|windows|macos]`（Godot 4.3 mono の出力テンプレートが必要）。出力版は `mods` を実行ファイルの横（macOS はアプリの `Contents/Resources`）から読む。macOS 版は署名していないので、mac で `codesign --force --deep --sign - SandBoxGame.app` が必要な場合がある（未確認）。
- ライセンス分類: 新しいファイル/フォルダを足したら `LICENSE` の別表に `[ENGINE]` または `[GAME]` を追記する（`tools/license-check/check.sh` で確認）。
- 機能一覧検査: `python3 -I tools/feature-checklist/check.py`（CI と同じ検査）。
- 不要な一時ファイルや作業済み worktree は、コミット済みか不要であることを確認して片付ける。

## 6. 日本語の文言（画面・警告・ツールの出力）

- 読み込みは「読み込み」（「読込」「読込み」は使わない）。「読み込める」「読み込んだ」と活用する。
- 完了・失敗の文は「〜した」「〜できない」に揃える（「〜しました」は使わない）。
- 文言に「升」は使わない（絵・ブロック・模様の語を使う）。「升」はコードのコメントの中の atlas の語に限る。
- 日本語の文に続く括弧は全角（）。半角の括弧は、座標・ID・ファイル名などの英数字だけを囲むときに限る。
- ID の前は半角空白（例: `ブロック ID`）。
- 文は「。」で終え、「。」を続けない。括弧の後に文が続くときは「（…）。」の形にする。見出しや一覧の項目には付けない。
- 警告は、先頭にファイル名を付け、何が起きて何をしたか（捨てる・読み飛ばす・使わない）を書く。
- 基準は `tests/Core.Tests/Issue204WordingTests.cs` が src/ と tools/ のソースで確かめる。

