# モブの種類と定義の設計（最初の完成版）

作成日: 2026-12-30（依頼で指定されたファイル名の日付） / 状態: 案。実装なし・実機確認なし（NOT RUN）。関連: #175（モブ）、#249（昼夜）、#297（drop）、#309（体力）。

前提: `2026-12-10-block-item-behavior-design.md`（状態機械・信号・作用）、`2026-12-28-survival-stats-design.md`、`2026-12-26-player-state-design.md`、`2026-12-27-biome-catalogue.md`。

## 1. 現状（コードを読んで確認。実行はしていない）

- `entities/*.json` は読込と検証だけ。キーは `id` / `health` / `speed` / `spawn{on, light{min,max}, limit}` / `behavior`（`EntityJson.cs`、`EntityDefinition.cs`）。未知のキーは定義ごと捨てる。
- `mods/base/entities/` も `mods/demo/entities/` も無い（定義は 0 件）。
- 出現、移動、当たり判定、描画、保存、ダメージはどれも無い。光の計算と昼夜も `src` に見つからない。
- 行動定義はブロック位置が前提。条件は `timer` / `chance` / `signal_at_least` / `player_interact` / `neighbor` / `has` / `all` / `any` / `not`、作用は `push` / `retract` / `take` / `give`。1 ティックに 1 遷移。
- 設計済みで未実装の作用: `become`、`spread`、`stat`、`set_spawn`（`become` / `spread` は汎用作用の設計、他は数値の設計）。

## 2. 既存ゲームの分類

記憶に基づく整理で、Web や実機では確かめていない（NOT VERIFIED）。略: MC=Minecraft、TR=Terraria、SB=Starbound、CK=Core Keeper、VH=Valheim、DS=Don't Starve。△は形が違う、または不確か。

| 分類 | MC | TR | SB | CK | VH | DS | 例 |
|---|---|---|---|---|---|---|---|
| 受動（家畜・小動物） | ○ | ○ | ○ | ○ | ○ | ○ | 牛、ウサギ、鹿 |
| 中立（攻撃されると反撃） | ○ | △ | ○ | △ | △ | ○ | 狼、蜂、ビーファロー |
| 敵対（地表） | ○ | ○ | ○ | ○ | ○ | ○ | ゾンビ、スライム |
| 地下・洞窟の敵 | ○ | ○ | ○ | ○ | ○ | ○ | 蜘蛛、コウモリ |
| 夜に出る・夜に強まる | ○ | ○ | △ | △ | ○ | ○ | ゾンビ、夜の群れ |
| 水棲 | ○ | ○ | ○ | △ | ○ | △ | 魚、ピラニア、海蛇 |
| 飛行 | ○ | ○ | ○ | △ | ○ | ○ | 蜂、コウモリ、蚊 |
| ボス | ○ | ○ | ○ | ○ | ○ | ○ | 祭壇や条件で呼ぶ大型 |
| 手懐け・飼う | ○ | △ | △ | ○ | ○ | ○ | 狼、ペット |
| 繁殖 | ○ | △ | △ | ○ | ○ | ○ | 餌で増やす |
| 村人・商人 | ○ | ○ | ○ | ○ | ○ | ○ | 取引 NPC |

- 受動、敵対、地下の敵、ボスは 6 本すべてにある。水棲、飛行、手懐けもほぼ共通。→ 最初の版に入れる。
- 繁殖と取引 NPC も多いが、最初の版には入れない。
  - Ruling: 繁殖と NPC は後にする — 子の成長や取引画面という別の仕組みが要る — 「飼う」遊びが薄ければ繁殖を先に足す。

## 3. ロスター（12 種）

明るさは 0〜15。時刻の `day` / `night` は #249 の時計を使う。上限はプレイヤー周辺の同時数。数値は仮で、遊んで調整していない（NOT RUN）。

| # | 名前 | ID | 区分 | 出現（バイオーム / 足元・媒質 / 明るさ / 時刻） | HP / 速さ / 上限 | 役割 |
|---|---|---|---|---|---|---|
| 1 | ウシ | base:cow | 受動 | plains / grass / 9〜15 / day | 10 / 1.2 / 8 | 肉と革 |
| 2 | ニワトリ | base:chicken | 受動 | plains / grass / 9〜15 / day | 4 / 1.2 / 8 | 時間で卵を落とす |
| 3 | ウサギ | base:rabbit | 受動（逃げる） | plains, tundra / grass, snow / 9〜15 / day | 3 / 3.0 / 6 | 近づくと逃げる |
| 4 | イノシシ | base:boar | 中立 | plains, taiga / grass / 7〜15 / いつでも | 12 / 2.5 / 4 | 叩くと突進 |
| 5 | オオカミ | base:wolf | 中立・手懐け | taiga, tundra / grass, snow / 7〜15 / いつでも | 16 / 3.0 / 4 | 骨で仲間にする |
| 6 | ミツバチ | base:bee | 中立・飛行 | plains / 空中（草の上） / 9〜15 / day | 4 / 2.0 / 5 | 1 匹を叩くと群れが怒る |
| 7 | コウモリ | base:bat | 受動・飛行・夜 | 全部 / 空中 / 0〜4 / night（洞窟は常時） | 3 / 2.5 / 6 | 暗い所の雰囲気 |
| 8 | サカナ | base:fish | 水棲 | 水のある全部 / water の中 / 問わない / いつでも | 3 / 1.8 / 10 | 食料 |
| 9 | スライム | base:slime | 敵対 | plains, 泥炭湿原 / 固体 / 0〜7 / いつでも | 8 / 1.2 / 6 | 跳ねて接触ダメージ。死ぬと小スライム 2 体 |
| 10 | ゾンビ | base:zombie | 敵対・夜 | 全部 / 固体 / 0〜7 / night | 20 / 1.6 / 8 | 夜の脅威。朝に消える |
| 11 | ホラアナグモ | base:cave_spider | 敵対（洞窟） | 全部（地下） / stone / 0〜4 / いつでも | 14 / 2.4 / 4 | 壁を登り、跳びかかる |
| 12 | コケの巨像 | base:moss_golem | ボス | 自然出現なし。祭壇ブロック `base:moss_altar` を夜に使う | 150 / 1.4 / 1 | 踏みつけ、岩投げ、半分で怒り |

- 依頼の枠: 受動（1〜3）、中立（4〜6）、敵対（9〜11）、夜（7、10）、水（8）、飛行（6、7）、ボス（12）、手懐け（5）。
- バイオーム ID は目録と設計上の名前（tundra、taiga など。実際の ID は実装時に合わせる）。このブランチで追跡中の `mods/base` にバイオーム定義は無く、平原以外が入るまでは平原だけに出る。
- Ruling: 名前と見た目は独自に作り、他作品の固有キャラは使わない — 権利 — 一般的な動物と民話の名前（ゾンビ等）は残す。
- Ruling: 水棲の敵対は最初の版に入れない — 水中移動（#243）が未実装で、戦えない — 海が単調ならピラニアを 13 種目にする。
- Ruling: 爆発する敵は入れない — 建築ゲームで建物が壊れる — 緊張感が足りなければ、地形を壊さない爆発を足す。

## 4. 各モブに要る動き

記法: 状態[条件→遷移先]。`*` は §5 の未実装の仕組み。`timer`、`chance`、`has`、`take`、`give`、信号はエンジンにある（ただし今はブロック向け）。

| モブ | 状態と遷移 | 条件・作用 | 信号 |
|---|---|---|---|
| ウシ | idle ⇄ wander（timer, chance）、hurt* → flee → idle | motion*、drops* | なし |
| ニワトリ | idle ⇄ wander、timer 6000 → lay → idle | spawn_item*（卵）、flee* | なし |
| ウサギ | idle ⇄ hop、near*(player, 6) → flee | motion*（jump, flee） | なし |
| イノシシ | idle ⇄ wander、hurt* → chase → attack → chase、遠い → idle | near*、damage* | なし |
| オオカミ | wild: idle / wander / chase。使用 + has 骨 + chance → tamed: follow ⇄ sit、主人の敵を chase | take、set_owner*、var*、follow*、teleport* | なし |
| ミツバチ | hover、hurt* → angry → attack → calm | fly*、alert*（仲間に知らせる） | なし |
| コウモリ | rest ⇄ flutter（chance, time*） | fly* | なし |
| サカナ | swim ⇄ idle、near* → dart | swim*、水の外は damage* | なし |
| スライム | wait ⇄ jump_at（near*）、死亡 → split | death*、spawn_entity*、damage* | なし |
| ゾンビ | wander → chase（near*）→ attack。time*=day → despawn | damage*、remove* | なし |
| クモ | lurk → chase → leap → attack | climb*、damage* | なし |
| 巨像 | rise → walk → stomp / throw（timer, chance）→ walk、体力半分以下 → enraged | var* / stat*、spawn_entity*（岩）、boss* | 祭壇ブロックが受ける（下記） |

- 信号を使うのはボスの呼び出し側だけ。祭壇は `signal_at_least` でも起動できるので、装置で呼び出す建築ができる。モブ本体が信号を出す・受ける機能は最初の版には要らない。
- 祭壇は行動定義で書く: `all[player_interact, time: night, has: 供物]` → `take` と `spawn_entity*`。ブロックは mod の JSON で、C# に ID を書かない。

## 5. エンジンに無い仕組み（すべて汎用の追加。モブ別の C# 型は作らない）

どれも特定のモブやブロックの ID を C# に書かず、どの mod の JSON からも使える形にする。JSON のキー名は案。

| 名前（案） | 内容 | 使うモブ |
|---|---|---|
| `entity_runtime` | 個体の生成、ティック、位置、当たり判定、重力、チャンク単位の保存と解放 | 全部 |
| `entity_behavior` | 行動定義を個体に適用。個体ごとの状態・timer・乱数の種（今の chance は位置と定義で決まり、同じマスの 2 体が同じ値になる） | 全部 |
| `global_transitions` | どの状態からも効く遷移（hurt、死亡、朝）。状態ごとの重複を避ける | 4〜7, 10, 12 |
| `spawn_rules` | `spawn` を拡張: `biomes`、`medium`（ground/water/air）、`time`、`chance`、`group`、`near_player` 距離、遠距離の自然消滅 | 1〜11 |
| `light_level` | ブロックと空の明るさ 0〜15。読込済みの `spawn.light` が使う | 出現全般 |
| `day_clock` | 昼夜の時計と条件 `time`（#249） | 7, 10, 12, 出現 |
| `biome_query` | 位置のバイオーム ID を引く | 出現 |
| `motion` | 状態の欄: idle / wander / approach / flee / follow / jump。経路は最初は直進と段差越え | 全部 |
| `locomotion` | walk / swim / fly / climb の切替 | 6〜8, 11 |
| `near` | 条件: 対象（player / タグ / owner）、距離、見通し | 3〜6, 9〜12 |
| `damage` | 作用: 対象へのダメージと吹き飛ばし。接触も含む | 戦う全部 |
| `player_attack` | プレイヤーが個体を叩く操作 | 全部 |
| `hurt_death` | 条件 `hurt`、`death` | 1, 4〜6, 9, 12 |
| `entity_stats` | 体力などの数値。数値の設計の `stats` を個体にも使う。条件 `stat` / 作用 `stat` は設計済み・未実装 | 全部 |
| `drops` | 個体の落とし物（#297 と同じ形式 `[{item,count,chance}]`）と落下アイテム | 1〜5, 8〜12 |
| `spawn_entity` | 作用: 別の個体を出す。`spawn_item` はアイテムを出す。ブロックからも使える | 2, 9, 12 |
| `remove` | 作用: 自分を消す | 10 |
| `owner_vars` | 個体の持ち主と保存される変数。`set_owner`、`teleport` | 5 |
| `entity_interact` | 個体への右クリック（`player_interact` を個体で受ける）と条件 `held`（手に持つアイテム） | 5 |
| `alert` | 作用: 範囲内の同じタグの個体に `hurt` 相当を知らせる | 6（5 の群れにも） |
| `entity_tags` | 対象の指定に使うタグ | near、alert |
| `entity_model` | 箱の組み合わせのモデル、色、歩行と攻撃のアニメーション（Godot 層） | 全部 |
| `boss_bar` | 定義の `boss: true` で体力の帯を出す | 12 |

前提として既存の Issue で未実装のもの: 体力と死亡（#309）、drop（#297）、昼夜（#249）、水中移動（#243）。効果音（#280）はあれば良い。

## 6. JSON の形（案。今の読込では未知のキーとして捨てられる）

```json
{ "id": "base:wolf", "health": 16, "speed": 3.0,
  "tags": ["base:animal", "base:wolf"],
  "locomotion": "walk",
  "size": [0.8, 0.8, 1.2],
  "spawn": { "on": ["base:grass", "base:snow"], "biomes": ["base:taiga", "base:tundra"],
             "light": { "min": 7, "max": 15 }, "group": [2, 4], "limit": 4 },
  "drops": [],
  "behavior": "base:wolf" }
```

```json
{ "id": "base:wolf", "initial": "idle",
  "states": {
    "idle": { "motion": { "idle": {} }, "transitions": [
      { "when": { "all": [ { "player_interact": true },
          { "has": { "item": "base:bone", "count": 1 } },
          { "chance": { "num": 1, "den": 3 } } ] }, "to": "tame" },
      { "when": { "hurt": true }, "to": "chase" },
      { "when": { "timer": 60 }, "to": "wander" } ] },
    "wander": { "motion": { "wander": { "radius": 8 } },
      "transitions": [ { "when": { "timer": 100 }, "to": "idle" } ] },
    "chase": { "motion": { "approach": { "target": "attacker" } },
      "transitions": [ { "when": { "timer": 200 }, "to": "idle" } ] },
    "tame": { "on_enter": [ { "take": { "item": "base:bone", "count": 1 } },
                            { "set_owner": {} } ],
      "transitions": [ { "when": { "timer": 1 }, "to": "follow" } ] },
    "follow": { "motion": { "follow": { "target": "owner", "distance": 3 } },
      "transitions": [ { "when": { "player_interact": true }, "to": "sit" } ] },
    "sit": { "motion": { "idle": {} },
      "transitions": [ { "when": { "player_interact": true }, "to": "follow" } ] } } }
```

- 骨を持たずに右クリックしても何も起きない。`has` は所持品を見るので、「手に持つ」にするなら `held` に替える。
- chance が外れた場合も骨を減らすなら、試行の状態を 1 つ足す。例は「成功したときだけ消費」。
- 互換: 既存の必須キー（`id`、`health`、`speed`）は変えない。追加は任意キーにし、`spawn.on` は文字列と配列の両方を受ける。
- ブロックから使えない条件（`near`、`hurt`）が入った行動定義をブロックが指した場合は、読込時に警告して無効にする（`has` の存在しない参照と同じ扱い）。

## 7. 実装の順（各段で遊べる状態にする）

1. `entity_runtime`、`entity_behavior`、`motion`（walk）、`entity_model`、`spawn_rules`（昼夜と光なし） → ウシ、ニワトリ、ウサギ
2. `entity_stats`、`player_attack`、`damage`、`hurt_death`、`drops`、`near` → イノシシ、スライム
3. `day_clock`、`light_level`、`biome_query` → ゾンビ、クモ
4. `locomotion`（fly / swim） → ミツバチ、コウモリ、サカナ
5. `entity_interact`、`owner_vars` → オオカミ
6. `boss_bar`、`spawn_entity`、祭壇 → コケの巨像

## 8. 未確認と残る不確かさ

- 動き、当たり、難しさ、出現の多さ、見た目の手触りはすべて NOT RUN。体力・速さ・上限・timer は仮の値。
- 多数の個体を毎ティック評価する負荷は NOT VERIFIED。まず合計上限（例 64）と、遠い個体の停止を入れる。
- 地下の判定と壁登りの経路探索は、実装時に決める。
- マルチプレイ（#318）の同期は範囲外。個体はサーバーが持つ前提にする。
- Ruling: モブも行動定義（状態機械）の形式を使い、別の AI 言語を作らない — mod 作者が覚える形式が 1 つで済む — 追跡や経路が複雑になると状態が増える。その場合は `motion` の種類を増やす。
- Ruling: 移動は作用（on_enter の一回きり）ではなく状態の欄 `motion` にする — 移動は状態にいる間続く — 1 状態で複数の動きが要るなら配列にする。
