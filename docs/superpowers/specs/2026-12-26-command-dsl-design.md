# コマンド DSL の設計（#319）

状態: 設計のみ。実装と実行確認は NOT RUN。

## 1. 方針

- `mods/<名前空間>/motions/*.motion` に書くテキスト形式。読込時に既存の `BehaviorDefinition` と `AnimationDefinition` へ変換し、同じ検証と同じ `BehaviorEngine` で動く。JSON も引き続き書ける。
- ブロックは `"behavior": "ns:name"` で指す。ブロック ID は mod 側にだけ書く（8b）。
- 「実行する命令列」ではなく、ブロックごとに状態を持つ仕組みにする。

## 2. 文法

```
file    = "motion" ID "{" "start" NAME { state | seq } "}"
state   = "state" NAME "{" { "signal" 0..15 | do | animate | rule } "}"
seq     = "sequence" NAME "{" { do | animate | "wait" T | repeat } "->" NAME "}"
repeat  = "repeat" 1..64 "{" { do | animate | "wait" T } "}"
do      = "do" effect
effect  = "push" DIR "limit" N ["fill" ID] "over" T
        | "retract" DIR ["clear" ID] ["pull"] "over" T
rule    = ("when" cond | "after" T) "->" NAME
cond    = "interact" | "signal" ">=" N | "neighbor" DIR [ID] ["is" NAME]
        | cond "and" cond | cond "or" cond | "not" cond | "(" cond ")"
animate = "animate" T ["loop"] [EASE] "{" { T ":" { ("pos"|"rot"|"scale") x y z } } "}"
T       = 整数 + "t"（20t = 1 秒）
```

優先順位は `not`、`and`、`or`。`#` は行末までのコメント。
`rule` は書いた順に評価し、1 ティックに遷移は 1 回（現行と同じ）。

## 3. コマンドより書けること

| 機能 | 実現方法 | エンジン変更 |
|---|---|---|
| 状態機械（状態は保存される） | `state` | 不要 |
| 信号、隣の状態の参照 | `signal`、`neighbor` | 不要 |
| タイマー。20t 超の `after` / `wait` | 中間状態に分割 | 不要 |
| 順次実行、回数付きループ | `sequence` / `repeat` を状態に展開 | 不要 |
| 補間付きの移動・回転・拡大（見た目のみ） | `animate` | 不要 |
| コマ送り | 保持用キーフレームを挿入（ease `step`） | 不要 |
| 自分や相対位置の書き換え、範囲の塗り | 汎用効果 `become` / `spread`（#298、#299）、`set` / `fill` | 必要 |
| 乱数 | 条件 `chance N/M` | 必要 |
| 変数、カウンタ、演算 | ブロック状態に整数を持たせる | 必要（第 3 段階） |

**第 1 段階だけでは、コマンドより強力とは言えない。** 離れた位置の操作、エンティティの移動、複製、メッセージ、音が書けない。順序は、①変換器、②`become`、`set`、`fill`、`chance`、③変数とイベント。エンティティと音は土台ができてから別に設計する。

乱数は `hash(ワールドシード, 位置, ブロックごとの抽選回数)` とする。抽選回数は保存する。同じセーブと同じ操作なら同じ結果になる。

## 4. 上限

| 対象 | 上限 |
|---|---|
| 1 ファイル | 64 KiB |
| 展開後の状態数 | 1 定義 256 |
| `repeat` | 64 回、入れ子は 4 段 |
| 条件の入れ子 | 16（現行） |
| `after` / `wait` | 72000t |
| `over`、`push` の `limit` | 20t、12（現行） |
| `fill` | 512 マス |
| 1 ティックのマス書き換え総数 | 4096。超える作用は遷移ごと次ティックへ持ち越す（新設） |

無限ループは状態の循環になるが、遷移は 1 ティック 1 回なので停止しない処理にはならない。ただし、有効ブロック数に比例する走査の負荷には上限が無い（NOT VERIFIED）。

## 5. 例

持ち上がる扉（現行の効果だけで変換できる）:

```
motion mymod:lift_door {
  start closed
  state closed  { when interact -> opening }
  state opening { do push up limit 1 fill base:piston_head over 4t  after 4t -> open }
  state open    { when interact -> closing }
  state closing { do retract up clear base:piston_head over 4t  after 4t -> closed }
}
```

上が塞がって `push` できないときは、現行どおり `closed` のまま。

4 コマのアニメーション（向きの 4 段切り替え）:

```
motion mymod:spinner {
  start run
  state run {
    animate 20t loop step {
      0t:  rot 0 0 0
      5t:  rot 0 90 0
      10t: rot 0 180 0
      15t: rot 0 270 0
    }
  }
}
```

テクスチャを差し替えるコマ送りは現行の形式に無い。必要なら別の汎用機構を足す。
タイマーの無い状態で `loop` が再生され続けるかは NOT VERIFIED（`CurrentPlayback` の経過はタイマーが無いと増えない）。

## 6. 変換の規則

- 生成するアニメーション ID は `<motion の名前>_<状態名>`。
- 生成する状態名は `<sequence 名>__<番号>`。利用者の名前に `__` は使えない。
- 末尾のキーフレームは変換器が補う（`duration` と一致させるため）。
- 誤りは行と列を付けて警告し、その定義だけを捨てる。
- 同じ ID の JSON 定義があれば、DSL 側を捨てて警告する。

## 7. 判断

- Ruling: JSON ではなくテキストの DSL にして、既存の定義へ変換する — 読みやすく、実行系が 1 つで済む — 解析器が無駄になる（定義と保存は無事）
- Ruling: `do` は状態に入ったときの作用とする — `on_enter` と同じ意味 — 文法の追加が要る
- Ruling: ループは回数固定で展開する。`while` は作らない — 負荷が読込時に決まる — 変数導入後に文法を足す
- Ruling: 20t 超の待ちは中間状態にする — 保存形式を変えない — 状態数が増え、定義を編集すると途中の状態は `initial` に戻る
- Ruling: `over` と `animate` の上限は分ける（`animate` は 72000t） — 見た目は盤面を変えない — 長い定義の扱いを後で絞る
- Ruling: 乱数は抽選回数を保存する決定的な方式にする — 再現でき、マルチプレイでも揃えやすい — 保存形式の移行が要る
- Ruling: コマンドの文字入力欄（チャットから実行）は今回作らない — #319 の目的は動きの記述 — 利用者が入力欄を期待していれば追加設計が要る
- Ruling: `.motion` は `LICENSE` の分類を実装時に確かめる — CLAUDE.md 6 — 分類漏れで検査が落ちる
