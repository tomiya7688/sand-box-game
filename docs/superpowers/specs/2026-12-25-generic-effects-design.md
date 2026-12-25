# 一般的な効果の設計（#297 / #298 / #299）

エンジンはブロック ID を持たない。ID とタグは JSON にだけ書く。以下は読み取りに基づく案で、すべて NOT RUN。

## #297: 収穫規則（`drops` / `requires_tool` / `tool`）

- ブロック: `drops: [{item, count}]`、`requires_tool: {kind, tier}`（任意）。アイテム: `tool: {kind, tier}`。
- 対象: プレイヤーが壊したマス。そのマスは空気になり、条件を満たせば `drops` が持ち物に入る。
- `drops` 省略時は、そのブロックを置くアイテム（無ければ何も出ない）。`[]` は何も出ない。
- `kind` は自由な文字列なので、ID に依存しない。

```json
{ "id": "base:iron_ore", "opaque": true, "color": [150,120,100],
  "drops": [{ "item": "base:raw_iron", "count": 1 }],
  "requires_tool": { "kind": "pickaxe", "tier": 1 } }
{ "id": "base:stone_pickaxe", "tool": { "kind": "pickaxe", "tier": 1 } }
```

未決: 持ち物が先に必要（inventory-screen 設計）。道具不足で「壊れるが出ない」（推奨）か「壊れない」か。硬さと掘る時間。

## #298: 効果 `become`

- `{"become": {"block": "ns:name"}}`: 自分のマスを置き換える（空気は `base:air`）。新ブロックは初期状態から始まる。`on_enter` の最後にだけ書ける。
- 実装注意: 置換後に `BehaviorEngine` が古い状態を書き戻さないこと。

```json
{ "id": "base:fire", "initial": "burning", "states": {
  "burning": { "transitions": [{ "when": {"timer": 20}, "to": "out" }] },
  "out": { "on_enter": [{ "become": {"block": "base:air"} }] } } }
```

燃え移りは、板の behavior が `neighbor`（`base:fire`）を見て `become` する。追加の仕組みは不要。

注意: 現状、behavior を持つブロックは右クリックが操作になり、面に設置できない。`player_interact` を使う定義だけに限る修正が要る。

未決: 燃える対象、延焼の速さ、見た目、多数の板が毎ティック走査される負荷（NOT VERIFIED）。

## #299: 効果 `spread`

- `{"spread": {"dirs": [...], "block": "ns:name", "state": "s", "into": [{"block": "ns:name", "state": "任意"}]}}`
- 各方向の隣が `into` に一致すれば、`block` を状態 `state` で置く。不一致と未読込は飛ばし、遷移は失敗しない。
- 距離は状態名で持つので、距離ごとのブロックは不要。停止は最後の状態が `spread` しないこと、引きは `neighbor` と `become` で書く。

```json
{ "id": "base:water", "initial": "source", "states": {
  "source": { "on_enter": [{ "spread": {"dirs": ["down","north","east","south","west"],
      "block": "base:water", "state": "flow1", "into": [{"block": "base:air"}]} }],
    "transitions": [{ "when": {"timer": 5}, "to": "source" }] },
  "flow1": { "transitions": [{ "when": {"all": [{"timer": 5}, {"not": {"any": [
      {"neighbor": {"dir": "up", "block": "base:water"}},
      {"neighbor": {"dir": "north", "block": "base:water", "state": "source"}},
      {"neighbor": {"dir": "east", "block": "base:water", "state": "source"}},
      {"neighbor": {"dir": "south", "block": "base:water", "state": "source"}},
      {"neighbor": {"dir": "west", "block": "base:water", "state": "source"}}]}}]}, "to": "dry" }] },
  "dry": { "on_enter": [{ "become": {"block": "base:air"} }] } } }
```

例は 1 段分。段を増やすには `flow2` 以降を足す。落下した水の扱いは例では簡略。自己遷移（`to` が同じ状態）で `on_enter` が再実行される（コード読みのみ）。

未決:
- 流れる距離と速さ（`timer` は最大 20）、水源の増殖、水と溶岩の反応。
- 水位の見た目は状態別の描画が必要で、この案の範囲外。
- 地形の水がすべて毎ティック走査される負荷（NOT VERIFIED）。「隣が変わるまで休む」汎用機構が要る可能性。
- 同じマスへの競合は処理順（Y、Z、X）で先勝ち。

## 効果 `replace`

- `{"replace": {"block": "ns:name"}}` は、自分のマスを指定のブロックに置き換える。同じ ID への `replace` は変更なしとして扱い、状態を保つ。理由は、再適用されただけでタイマーや進みがリセットされないようにするため。
- 状態をリセットしたいブロックは、先に別の ID に変えること。
