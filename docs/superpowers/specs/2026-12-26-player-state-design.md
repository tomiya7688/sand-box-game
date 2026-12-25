# プレイヤーの数値、所持品、アイテムを使う仕組みの設計（#308 #309 #310 #313 #314）

すべて案。実装なし（NOT RUN）。エンジンはブロック・アイテム・数値の ID を持たず、ID は JSON にだけ書く。

## 共通の規則

- 状態は `src/Core/Player/PlayerState.cs`（新設、Godot 非依存）に置く: 数値、所持品（アイテム名 → 個数）、リスポーン地点。保存は `players/local.json`（新設）。マルチではサーバーが持つ。
- 最大値 72000 は条件の timer（`EffectLimits.MaxTimerTicks`）だけに使う。push / retract の上限は `EffectLimits.MaxTicks` = 20 のまま（`BehaviorJson.cs:301, 321`）。PlayerX/Y/Z は上限の対象外で、正常な保存のたびに（チャンク保存に失敗した回を除く。Main.cs:13-15）現在位置から上書きする（`Main.cs:647-648`。保存される値は、保存した時点の最後の位置）。
  - Ruling: 72000 の上限はタイマー（`MaxTimerTicks`）だけに使い、プレイヤー位置（PlayerX/Y/Z）の上限としては使わない。位置は定期保存のたびに上書きする — 位置を上限で間引くと、再起動後の位置がずれるため — 間引きを入れると、再起動後の位置が最大 0.5 マスずれる。上書きを毎回にしても書き込みが少し増えるだけで、挙動は変わらない。
- 操作者: `BehaviorEngine.Interact(pos, player)` が操作者を一時的に覚える（保存しない）。操作者がいない遷移（timer だけ等）で、プレイヤー向けの条件か効果を含むものは採らない（`not` の中でも同じ）。
- 効果の列は全部成功するか、何も起きないか。`take` の不足などで失敗したら、その遷移を飛ばす（push の失敗と同じ扱い）。
- 存在しない item / stat を指す遷移は、読込時に警告して無効にする（ただで `give` されないように）。アイテムは行動定義より後に読むので、解決は読込の最後に行う（`ModLoader.cs`）。

## 1. プレイヤーの数値

`mods/<名前空間>/stats/*.json`（新しいフォルダ）。

```json
{ "id": "base:health", "min": 0, "max": 20, "initial": 20,
  "change": [
    { "every": 80, "add": 1,  "when": { "stat": { "id": "base:hunger", "at_least": 18 } } },
    { "every": 80, "add": -1, "when": { "stat": { "id": "base:hunger", "at_most": 0 } } } ],
  "at_min": { "respawn": { "after": 60 } } }
{ "id": "base:hunger", "min": 0, "max": 20, "initial": 20,
  "change": [ { "every": 1200, "add": -1 } ] }
```

- 回復と減少は同じ `change`。`every` は `TickScheduler.TickCount` で数えるので、20 の上限を受けない。
- 値は min〜max に丸める。`at_min.respawn` は、`after` ティック後にリスポーン地点へ移し、全数値を initial に戻す。所持品は残す。
- 条件 `stat`（`at_least` / `at_most`）と効果 `{"stat": {"id": "...", "add": n}}` を足す。
- src: `Core/Mods/StatJson.cs`（新設）、`ModLoader.cs`、`Core/Player/`、`TickScheduler.cs`、`Godot/GraphicsHud.cs`（表示）。
- 未決: ダメージ源。今のプレイヤーは飛行カメラで、衝突、落下、接触の契機が無い。`stat` 効果は操作かアイテム使用でしか起きない。空腹を入れるかは利用者の確認が要る（#310）。

## 2. 所持品の条件と効果

```json
{ "id": "base:workbench", "initial": "idle", "states": {
  "idle": { "transitions": [
    { "when": { "all": [ { "player_interact": true },
        { "has": { "item": "base:log_item", "count": 1 } } ] }, "to": "planks" } ] },
  "planks": {
    "on_enter": [ { "take": { "item": "base:log_item", "count": 1 } },
                  { "give": { "item": "base:planks_item", "count": 4 } } ],
    "transitions": [ { "when": { "timer": 1 }, "to": "idle" } ] } } }
```

- 条件は `has`、効果は `take` と `give`。ブロックの定義は `behavior` でこれを指すだけ。
- レシピ 1 件につき状態 1 つ。遷移は上から評価し、最初に成立したレシピが作られる。
- src: `Condition.cs`、`StateEffect.cs`、`BehaviorJson.cs`（`ConditionKeys`、`EffectKeys`）、`BehaviorEngine.cs`、`EffectPlanner.cs`（所持品の写しに対して計画）、`ModLoader.cs`。
- 未決: レシピを選ぶ画面、形のあるレシピ、スタック上限、設置でアイテムを減らすか、Undo で所持品を戻すか。所持品の画面は `2026-12-25-inventory-screen-design.md`。

作業台（#308）の決定:

- Ruling: 作業台は、遷移の順で `has` 条件が成り立つ最初のレシピを使う（最小版、選択画面なし） — エンジンの変更が要らず、選択画面はレシピが増えてから足せる — 選択画面か手持ち条件を足すときに、作業台の JSON を書き直すことになる。
- 未決（作業台が端から端まで動くのを止めている）: 材料を手に入れる方法がこの設計に無い。#297（drop）か初期所持品が必要（#297 の内容は NOT VERIFIED）。
- Ruling: 作業台の設計は材料の入手を待たない — 条件と効果の形は入手方法に依存しない — 最初の版は、所持品を先に入れた状態でしか試せない。
- Ruling: 操作者を知るため、`Interact(pos)` を `Interact(pos, player)` に変える（今は `BehaviorEngine.cs` が `Interact(WorldPos pos)`、呼び出しは `PlayerController.cs`） — `has` / `take` / `give` は誰の所持品かが決まらないと評価できない — 呼び出し側とテストをもう一度直すことになる。

### 作物の収穫（#313）

```json
"ripe": { "transitions": [ { "when": { "player_interact": true }, "to": "harvest" } ] },
"harvest": { "on_enter": [ { "give": { "item": "base:wheat", "count": 1 } } ],
             "transitions": [ { "when": { "timer": 1 }, "to": "young" } ] }
```

- 成長は状態の遷移。水は、作物が `neighbor`（down が耕地の `wet` 状態）を、耕地が隣の水を見る。種まきは種アイテムの `places_block`。
- 未決: 段階ごとの見た目。状態が切り替えられるのはアニメーションだけの見込み（NOT VERIFIED）。段階を別ブロックにするなら、`2026-12-25-generic-effects-design.md` の `become`（未実装）を使う。耕地の上だけに種を置く制限と、耕す操作も未決。

## 3. アイテムを使う

```json
{ "id": "base:bread",
  "use": {
    "when": { "not": { "stat": { "id": "base:hunger", "at_least": 20 } } },
    "effects": [ { "take": { "item": "base:bread", "count": 1 } },
                 { "stat": { "id": "base:hunger", "add": 5 } } ] } }
```

- `use.when` は任意で、`has` / `stat` と `all` / `any` / `not` だけ。`use.effects` は `take` / `give` / `stat` だけ。
- 右クリックの優先順: `player_interact` を持つブロック → 持っているアイテムの `use` → `places_block` の設置。
- 今は behavior を持つブロックすべてが右クリックを取る（`EditBlock`、`PreviewTarget`）。耕地の上に種を置けるよう、`player_interact` を使う定義に限る。
- src: `ItemJson.cs`、`ItemDefinition.cs`、`ModLoader.cs`、`PlayerController.cs`（選択をブロック ID からアイテム ID へ）、`Main.cs`（枠の作り方）。
- 未決: 長押しの使用時間、空に向けた使用と連打の間隔の調整。

## 4. リスポーン地点

```json
"idle": { "transitions": [ { "when": { "player_interact": true }, "to": "used" } ] },
"used": { "on_enter": [ { "set_spawn": {} } ],
          "transitions": [ { "when": { "timer": 1 }, "to": "idle" } ] }
```

- `set_spawn` は、操作者の地点をそのブロックの 1 マス上にし、ブロックの位置と ID を覚える。リスポーン時に違うブロックなら、ワールドの初期地点へ戻る。
- 初期地点は今は無い。`world.json` の `PlayerX/Y/Z` は、定期保存（自動保存）が成功するたびに、その時点の現在位置で上書きされる（`Main.cs:647-648`。終了時だけではない。チャンク保存に失敗した回は書かない）。`WorldInfo.cs` に初期地点を別項目で足す。
- src: `StateEffect.cs`、`BehaviorJson.cs`、`EffectPlanner.cs`、`Core/Player/`、`WorldInfo.cs`、`Main.cs`。
- 未決: 就寝で夜を飛ばすこと（昼夜の仕組みが無い）。地点が塞がれた場合。

## timer の上限と長い連鎖

- 条件の `timer` は 1〜72000 ティック（`EffectLimits.MaxTimerTicks`、最大 1 時間。検査は `BehaviorJson.cs:423-424`）。72000 の上限は条件の `timer` だけに使い、push / retract の `ticks` には使わない。push / retract の `ticks` は 1〜20 ティック（`EffectLimits.MaxTicks`）のまま。
- 決定（実装済み）: 条件の `timer` の上限だけを 72000（1 時間）に分けて上げた。push / retract の `ticks` は 20 のまま。

### 定数

| 定数 | 値 | 対象 |
|---|---|---|
| `EffectLimits.MaxTicks` | 20 | push / retract の `ticks`（変更なし） |
| `EffectLimits.MaxTimerTicks` | 72000（実装済み） | 条件 `timer` の上限（`MaxTicks` とは別の定数で、同じ値にしない）。定義は `StateEffect.cs:24`、検査は `BehaviorJson.cs:423-424` |

### テストの更新（実装時に行う。この設計では編集しない）

- `tests/Core.Tests/DelayBlockTests.cs`（134 行目付近）は、変更後に 72001 を期待するように直す。

- 待っている間は毎ティック状態が書き戻され、チャンクは保存対象になり続ける。未読込チャンクでは時間が進まない。多数の作物の負荷は NOT VERIFIED。

## 実装の順

所持品（2）→ アイテムの使用（3）→ 数値（1）→ リスポーン（4）。timer の上限はどこでも入れられる。
