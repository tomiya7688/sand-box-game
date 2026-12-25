# 作業台・クラフト（#308）とベッド（#314）の調査メモ

- 対象行: `docs/superpowers/features/sandbox-common-features.md` の「作業台・クラフト」（未実装 #308）と「ベッド」（未実装 #314）。
- 読んだ Issue: #308、#314（読み取りのみ。本文の既存ゲーム欄は未確認の記述を含むため、下の外部事実には使わない）。
- 状態: 実装なし。エンジン上の動作確認は NOT RUN。

## 1. 既存ゲームで確かめた事実

出典は検索結果の要約までで、各ページ全文は読んでいない。

作業台（Minecraft）
- 作業台は 3x3 の格子で材料を組み合わせて作る。インベントリの 2x2 より多くの品目を作れる。（出典: Minecraft Wiki の Crafting Table 関連の転載ページ、minecraft-archive.fandom.com/wiki/Crafting_Table の検索要約）
- 形が決まったレシピ（shaped）と、配置に関係なく材料だけを見るレシピ（shapeless）がある。（出典: Gameserverkings のクラフトレシピ解説）
- 出力スロットの仕様は確認できなかった。Minetest/Luanti の wiki（wiki.luanti.org/Crafting）の検索要約では「有効な配置になると出力に出る」とあるが、Minecraft 向けの確認はできていない。

ベッド（Minecraft）
- 夜を飛ばせるのは、オーバーワールドの全員がベッドに入ったとき。割合はゲームルール `playersSleepingPercentage` で変えられる。（出典: Minecraft Wiki「Bed」、minecraft.fandom.com/wiki/Bed の検索要約）
- ベッドを使うと、そのベッドの近くがリスポーン地点になる。夜に寝る必要はなく、昼に使っても設定される。ベッドが壊れる、または塞がれると、リスポーン地点は失われる。（出典: 同上）
- Bedrock 版では、そのベッドを最後に使った人だけがそこでリスポーンできる。（出典: Minecraft Bedrock Wiki「Bed」の検索要約）

確認できなかった点
- Terraria と Dragon Quest Builders 2 の作業台・ベッドは調べていない。
- Luanti の shaped/shapeless の既定値は、Issue 本文の記述どおりで、このメモでは確認していない。

## 2. このエンジンの現状（src を読んだ結果）

- ふるまいの効果キーは `push` / `retract` / `take` / `give` / `replace`。条件は `timer` / `signal_at_least` / `player_interact` / `all` / `any` / `not` / `neighbor` / `chance` / `has`（src/Core/Behavior/BehaviorJson.cs:11, 376）。
- `take` / `give` / `has` は行為者（プレイヤー）の持ち物に作用する（src/Core/Behavior/BehaviorEngine.cs:218, 287）。`base:wheat_seed_stage_3` が `give` を使っている（mods/base/behaviors/wheat_seed_stage_3.json）。
- リスポーン地点は `PlayerState` の読み取り専用プロパティで、コンストラクタで一度だけ決まる（src/Core/Player/PlayerState.cs:14, 76）。JSON からは変えられない。
- 時刻（昼夜）の概念は src に見つからなかった（`daylight` / `time_of_day` / `night` の検索は 0 件）。
- レシピ、ブロックごとの持ち物スロット、作業台の UI は src に見つからなかった（`recipe` / `craft` の検索は src では 0 件。docs の設計書にのみ言及がある）。

## 3. 判定（JSON で書けるか）

作業台・クラフト（#308）
- 判定: 一般的な仕組みを 1 つ足す必要がある。ブロックが自分の持ち物スロットを持つ仕組みと、格子の形（shaped / shapeless）に合う材料を出力スロットへ置く仕組みを、汎用の「レシピ」として足す。
- 既存の仕組みだけでできるのは、接触したら `has` で材料を確かめ、`take` で消費して `give` で完成品を渡す、固定の 1 種類だけ。これは JSON で書ける見込みだが、NOT RUN（未検証）。

ベッド（#314）
- 判定: 一般的な仕組みを 2 つ足す必要がある。（a）効果「このマスをリスポーン地点にする」（プレイヤー状態を変える）、（b）世界の時刻の値と「全員が就寝中か」の判定。時刻を進める効果も含む。
- 既存の効果とゲームの状態だけでは、どちらも JSON で書けない（上の 2 の根拠）。

## 4. 次に決めること（未決）

- 作業台: 格子の大きさ、出力スロットの取り出しの扱い、レシピをどの mod の JSON に書くか。
- ベッド: 就寝の人数割合、昼に使ったときの扱い、リスポーン地点が壊れた後の扱い。
