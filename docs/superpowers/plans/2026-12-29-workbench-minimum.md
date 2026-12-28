# 作業台（最小版）実装ブリーフ — 案 A（JSON のみ）

対象: `docs/superpowers/specs/2026-12-29-workbench-brief.md` の §6「案 A」。C# の新しい ID は作らない。
状態: 計画のみ。実装・テスト実行は未実施（NOT RUN）。[要確認] は、コードで直接確かめていない主張。

## 1. 現状（origin/main で確認済み）

作業台の最小版に必要なファイルは、すでに `mods/base` にある。新規に足す JSON は必須ではない。

| 種類 | パス | 状態 |
|---|---|---|
| 作業台のブロック | `mods/base/blocks/workbench.json`（id `base:workbench`、behavior `base:workbench`） | 既存 |
| 作業台の行動 | `mods/base/behaviors/workbench.json`（操作で `crafting` → `craft` の station `base:workbench` → タイマーで戻る） | 既存 |
| 作業台のアイテム | `mods/base/items/workbench_item.json`（`places_block: base:workbench`） | 既存 |
| レシピ | `mods/base/recipes/planks.json`、`ladder.json`、`slab.json`、`bread.json`（すべて station `base:workbench`） | 既存 |

判断: 既存の JSON で最小版は足りるので、実装者は **新しい JSON を足さずに、テストを足すだけ** で始める。
Ruling 候補: 新規ファイルは作らない — 既存の 4 レシピで station 経路を確かめられる — 間違っていた場合の費用: 小（レシピを 1 件足すだけ）。

## 2. 足すファイル（mods/base）

- 必須: なし。
- 任意: レシピを 1 件増やすときだけ `mods/base/recipes/<名前>.json` を足す。材料と個数は spec に無いので、ここでは決めない。[要確認]
- 変更禁止: `mods/base/blocks/workbench.json`、`mods/base/behaviors/workbench.json`（今の station 名を変えると既存レシピが壊れる）。

## 3. レシピ JSON の書式（src/Core/Mods/RecipeJson.cs で確認済み）

```json
{
  "id": "base:<名前>",
  "station": "base:workbench",
  "ingredients": [ { "item": "base:<項目>", "count": 1 } ],
  "result": { "item": "base:<項目>", "count": 1 }
}
```

- キーは `id`、`station`、`ingredients`、`result` の 4 つだけ。未知のキー・重複キーは拒否される（警告のみで、読込は止まらない）。
- `id` と `station` は名前空間付き ID（`ns:name`）。`station` の値は `base:workbench`。
- `ingredients` は 1 件以上の配列。同じ `item` を 2 回書くと拒否される。
- `count` は整数で 1〜9999（`EffectLimits.MaxItemCount = 9999`、`StateEffect.cs:51` で確認済み）。
- 材料と完成品の `item` は、全 mod の項目を読んだ後に解決される（ModLoader.LoadRecipes、`ModLoader.cs:849` 付近で確認済み）。存在しない項目は警告を出して、そのレシピは作られない。
- `station` が `craft` を持つ行動定義に無いと、`WarnStationMismatches`（`ModLoader.cs:884`）が警告を出す。作業台の行動は `base:workbench` で `craft` を持つので、このレシピは作られる。[要確認: 警告の文言は実行して確かめていない]

## 4. 最初に書くテスト（TDD、先に失敗させる）

ファイル（新規）: `tests/Core.Tests/WorkbenchStationTests.cs`

内容:
- 既存の `tests/Core.Tests/WorkbenchCraftDataTests.cs` と同じ `RealModsRoot()` と `Load()` の形を使う（実の `mods/base` を読む）。
- 検査 1: `base:workbench_item` が登録されている。
- 検査 2: `base:planks`、`base:ladder`、`base:slab` の `Station` が `"base:workbench"`。
- 検査 3: 警告に `base:workbench` の station 不一致が無い（`report.Warnings` に `"作業台 base:workbench"` を含むものが 0 件）。
- 検査 4（この作業の本体）: `mods/base/recipes/*.json` を読み、`recipes.All` のうち Station が `base:workbench` のものが 1 件以上あること。

```csharp
[Fact]
public void BaseRecipes_WithWorkbenchStation_AreLoadedFromRealMods()
{
    var (report, _, recipes) = Load();
    var atWorkbench = recipes.All.Where(r => r.Station == "base:workbench").ToList();
    Assert.NotEmpty(atWorkbench);
    Assert.DoesNotContain(report.Warnings, w => w.Contains("作業台 base:workbench"));
}
```

[要確認: `recipes.All` が `IEnumerable<RecipeDefinition>` で `Station` を持つこと（WorkbenchCraftDataTests と ModLoader の利用から推定）。コンパイルで確かめる]

確認の基準: このテストは、既存コードで **最初から通る** はず。失敗させたいなら、一時的に `station` を `base:workbench_typo` にした JSON で確かめる（コミットしない）。[要確認]

## 5. 実行コマンド

```
cd .claude/worktrees/w-brief-workbench
dotnet test tests/Core.Tests --filter WorkbenchCraftDataTests        # [要確認: 実行していない]
dotnet test tests/Core.Tests --filter WorkbenchStationTests           # [要確認]
dotnet test tests/Core.Tests                                          # 全件 [要確認]
tools/license-check/check.sh                                          # テストファイルを足したときの分類確認 [要確認]
git status --short && git diff --stat
```

- Godot 上での作業台の操作・見た目は **未実施（NOT RUN）**。ヘッドレスのテストでは確認できない（CLAUDE.md §5）。
- 実装は `superpowers:subagent-driven-development` に従い、実装サブエージェント（haiku）に、このブリーフと §4 のテストだけを渡す。

## 6. 完了条件

- §4 のテストが実行され、結果（件数、失敗 0）が報告に書かれている。
- 既存の `mods/base/recipes` と `blocks/workbench.json`、`behaviors/workbench.json` に差分が無い（`git diff --stat` で確かめる）。
- 案 B（`station` の複数化、範囲の設備）には触れない。必要になったら別 Issue（spec §6）。
