# コマンド DSL 第 2 段階（#319）

状態: 設計のみ。実装と実行は NOT RUN。第 1 段階は `2026-12-26-command-dsl-design.md`。
違いは、乱数の方式（6 で置き換え）と変数の時期（第 3 段階から前倒し）。

コマンドを超える点は、保存される状態機械、向きに追従する相対座標、全部成功か全部不実行の書き換え、型と範囲のある変数、再現できる乱数、読込時に決まる負荷上限。エンティティや音は扱えないので、全面的に上回るわけではない。

## 1. 範囲の書き換え

汎用効果 `write` を 1 つ足す。`set` は 1 マスの `write`。

```json
{"write": {"from": [-1,0,2], "to": [1,2,2], "block": "base:air", "replace": ["base:stone"]}}
```

- 座標は自分からの `[右, 上, 前]`。向きで回し、向きが無ければ北。各成分は -32〜32 の定数。
- `replace` は上書きしてよいブロックの一覧か `"any"`。省略時は空気だけ。
- `movable: false` のブロックと自分のマスは飛ばす（自分は `become`、#298）。
- すでに目的の ID のマスは書かない（状態が初期化されない）。
- 置いたブロックは書いた側の向きと初期状態を持つ。消えたブロックの状態と変数は失われ、ドロップは出ない。
- 範囲に未読込か高さ外があれば失敗し、`push` と同じくその遷移を飛ばす。

## 2. 乱数

条件 `chance N/M` と変数への `random(a, b)`。

```
r = mix64(worldSeed, modSeed, x, y, z, tick, salt)
chance: r % M < N      random: a + r % (b - a + 1)
```

- `modSeed` は定義 ID の固定ハッシュ（FNV-1a）。`string.GetHashCode` は使わない。
- `tick` は保存されるワールドのティック（`WorldInfo.TickCount`）。`BehaviorEngine.TickCount` は保存されないので使わない。
- `salt` は定義内の抽選箇所の通し番号。
- 1 ≤ M ≤ 1000000、0 ≤ N ≤ M。
- `chance` は別途実装中。ハッシュは 1 つの関数を共有する。実装側との一致は NOT VERIFIED。

## 3. 変数

```
var count: int 0..3 = 0              # ブロックごと
world var total: int 0..999999 = 0   # ワールドで共有
```

- 型は `int`（32bit、範囲必須、超えたら端で止める）と `bool`。文字列と配列は無い。
- ブロック変数は 1 定義 8 個。ワールド変数は `ns:name` で 1 ワールド 256 個。名前は 64 バイトまで。
- 宣言の型や範囲が食い違うワールド変数は、後の定義を読込時に捨てる。
- 式は `+ - * / %`、比較、`random`。深さ 16、0 除算は 0。
- 条件はティック開始時の値を読む。代入は適用時の値で計算し、Y、Z、X 順に適用するので、複数ブロックの加算が失われない。
- `signal count` で変数を信号にできる（0〜15 に丸める）。
- 保存: ブロック変数は `BlockBehaviorState` とチャンクの保存形式に足す（版を上げる。配列を持つので record の等価比較を実装する）。ワールド変数は `WorldInfo` の任意項目にする。

## 4. 変換

| DSL | JSON |
|---|---|
| `do set [r u f] ID` | `write`（`from` = `to`） |
| `do fill [..] [..] ID replace A,B` | `write` |
| `do n = 式` | `{"var": {"name": "n", "value": 式}}` |
| `when chance 1/5` | `{"chance": {"num": 1, "den": 5}}` |
| `when count >= 3` | `{"compare": {...}}` |
| `var`、`world var` | 定義の `vars`、`world_vars` |
| `signal count` | 状態の `signal_var` |

文法の追加は `set`、`fill`、代入、`chance`、比較と、条件としての `after T`（`and` で組める）。JSON を直接書いても同じ検証を通る。

## 5. 上限と禁止

| 対象 | 上限 |
|---|---|
| `write` 1 回の範囲 | 512 マス |
| 1 遷移の `write` の合計 | 1024 マス |
| 1 ティックの書き換え総数 | 4096 マス |
| 1 定義の式と条件の節点 | 1024 |

- 予算は範囲のマス数で数える。1 回の呼び出しは分割しない。
- 予算を超える遷移や、このティックに書き換え済みのマスに重なる遷移は、遷移先名を `Deferred` として保存し、次のティックで条件を再評価せず最初に処理する（抽選のやり直しと後順位の飢えを防ぐ）。
- 書いたマスは、そのティックには動かさない。連鎖は 1 ティックに 1 段。
- 変数の変更は、同じ遷移の `write` と `push` が全部成功したときだけ反映する。
- 禁止: `while`、再帰、絶対座標、実行時に計算する座標や範囲、チャンクの強制読込、実行時の文字列解釈。
- 状態の循環は 1 ブロック 1 ティック 1 遷移なので停止性は保たれる。ブロックが自分を増やすことは可能で、1 ティックの量だけを制限する。
- マルチプレイではサーバーだけが実行する。
- 有効ブロック数に比例する走査と、4096 マス書き換え後の再メッシュが時間内に収まるかは NOT VERIFIED。

## 6. 例

壁の一部を開閉する扉（正面 2 マス先の 3×3）:

```
motion mymod:wall_door {
  start closed
  state closed  { when interact -> opening }
  state opening { do fill [-1 0 2] [1 2 2] base:air replace base:stone  after 10t -> open }
  state open    { when interact -> closing }
  state closing { do fill [-1 0 2] [1 2 2] base:stone  after 10t -> closed }
}
```

不規則なちらつき（上のランプを差し替える。2 種のランプは mod で定義する）:

```
motion mymod:flicker {
  start on
  state on  { do set [0 1 0] mymod:lamp_on  replace mymod:lamp_off  when after 2t and chance 1/5 -> off }
  state off { do set [0 1 0] mymod:lamp_off replace mymod:lamp_on   when after 2t and chance 1/2 -> on }
}
```

カウンタ（3 回押すと信号を出し、累計も数える）:

```
motion mymod:counter {
  var count: int 0..3 = 0
  world var total: int 0..999999 = 0
  start idle
  state idle { signal count  when interact -> add }
  state add  { do count = count + 1  do total = total + 1
               when count >= 3 -> fire  after 1t -> idle }
  state fire { signal 15  do count = 0  after 20t -> idle }
}
```

## 7. 判断

- Ruling: 書き換えは相対の定数座標だけ — 負荷が読込時に決まる — 可変長の構造物が作れず、式の座標を足す
- Ruling: 既定は空気だけを上書き — 建築を壊さない — `replace` を書く手間が増える
- Ruling: 抽選回数を保存せずティックを種にする — 指定の方式で保存が増えない — 同じ操作でも時刻が違えば結果が変わる
- Ruling: 超過は持ち越し、分割しない — 中途半端な形を残さない — 混雑時に遅れる
- Ruling: `movable: false` は書き換え不可 — 既存の属性で保護できる — 別の属性が要る
