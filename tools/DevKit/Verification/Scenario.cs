namespace SandBox.Core;

/// <summary>確認用の台本。初期状態を作り、操作と検査を順に並べたもの。</summary>
/// <param name="ExpectFiles">終了後に存在を確かめるファイル（SANDBOX_ART_DIR からの相対パス）。検査しないなら null。</param>
/// <param name="ExpectPngSizes">終了後に大きさ（幅と高さ）を確かめる PNG。検査しないなら null。</param>
public sealed record Scenario(string Name, ScenarioSetup Setup, IReadOnlyList<ScenarioStep> Steps,
    IReadOnlyList<string>? ExpectFiles = null, IReadOnlyList<PngSizeExpect>? ExpectPngSizes = null);

/// <summary>終了後に、SANDBOX_ART_DIR からの相対パス File の PNG が Width x Height であることを確かめる。</summary>
public sealed record PngSizeExpect(string File, int Width, int Height);

/// <summary>台本の初期状態。プレイヤーの位置と向き、置くブロックの一覧。NoFloor が true なら既定の平らな地面を作らない（開発用）。
/// TerrainOne が true なら terrain-1 系の地形で始める（seed 12345）。TerrainTwo は TerrainOne と併用し、洞窟あり（terrain-2）にする。両方 false は平らな地面。
/// Flying（既定 true）は開始が飛行か。false なら歩行（重力あり）で始める（#283）。
/// Reach はブロック操作の距離。省略はゲームと同じ。遠くから狙う台本だけが指定する。
/// RandomTickSpeed は区画あたりのランダムティックの数。省略は 0（画面の検査を乱数で揺らさない）。</summary>
public sealed record ScenarioSetup(double PlayerX, double PlayerY, double PlayerZ, double YawDegrees, double PitchDegrees,
    IReadOnlyList<SetupBlock> Blocks, bool NoFloor = false, bool TerrainOne = false, bool TerrainTwo = false,
    IReadOnlyList<SetupContainer>? Containers = null, bool Flying = true, double? Reach = null, int RandomTickSpeed = 0);

/// <summary>初期状態で入れておく容器の中身（容器のブロックは blocks で置く）。Items はアイテム名 → 個数。</summary>
public sealed record SetupContainer(WorldPos Pos, IReadOnlyDictionary<string, int> Items);

/// <summary>初期状態で置くブロック。</summary>
public sealed record SetupBlock(string Block, WorldPos Pos, Facing Facing);

/// <summary>台本の 1 手。</summary>
public abstract record ScenarioStep;

/// <summary>キーを押す。HoldSeconds の間押し続ける。</summary>
public sealed record KeyStep(string Key, double HoldSeconds) : ScenarioStep;

/// <summary>マウスボタンを押す。Button は "left" / "middle" / "right"（実際の押下は run.sh が xdotool で送る）。</summary>
public sealed record ClickStep(string Button) : ScenarioStep;

/// <summary>キーを押したままにする（down）、または離す（up）。Key は xdotool のキー名（実際の送信は run.sh）。フォーカスの手と組み合わせる（#136）。</summary>
public sealed record KeyHoldStep(string Key, bool Down) : ScenarioStep;

/// <summary>ウィンドウのフォーカスを移す。Target は "away"（別の窓へ）または "back"（Godot へ戻す）。実際の移動は run.sh（#136・#166）。</summary>
public sealed record FocusStep(string Target) : ScenarioStep;

/// <summary>マウスカーソルを画面上の座標（ピクセル）へ動かす。</summary>
public sealed record MoveStep(int X, int Y) : ScenarioStep;

/// <summary>左ボタンを押して From から To へ動かし、離す。Via があれば順に経由する。</summary>
public sealed record DragStep((int X, int Y) From, IReadOnlyList<(int X, int Y)> Via, (int X, int Y) To) : ScenarioStep;

/// <summary>文字列をキー入力として打つ。</summary>
public sealed record TypeStep(string Text) : ScenarioStep;

/// <summary>指定秒だけ待つ。</summary>
public sealed record WaitStep(double Seconds) : ScenarioStep;

/// <summary>窓を閉じる要求を送る（閉じるのは tools/visual-check/run.sh。ハーネスは何もしない）。Expect は stay（残る）か exit（終了する）。</summary>
public sealed record CloseStep(string Expect) : ScenarioStep;

/// <summary>視点を変える。Player が null なら位置は変えない。YawDegrees と PitchDegrees は setup と同じ意味（度）。
/// 位置を変えたときは、移した先のチャンクが読まれてメッシュが落ち着くまで次の手へ進まない。</summary>
public sealed record ViewStep(WorldPoint? Player, double YawDegrees, double PitchDegrees) : ScenarioStep;

/// <summary>画面を保存し、Expect の検査を行う。WithinSeconds の間は検査の成立を待つ。WaterTime があれば水の波の時刻をその値に固定する。</summary>
public sealed record SnapStep(string Name, IReadOnlyList<Expectation> Expect, double WithinSeconds, double? WaterTime = null) : ScenarioStep;

/// <summary>SnapStep で検査する期待値。</summary>
public abstract record Expectation;

/// <summary>選択中のブロックの ID。</summary>
public sealed record SelectedBlockExpect(string Block) : Expectation;

/// <summary>視線の先のブロックの ID。Block が null なら何にも当たらないことを期待する。</summary>
public sealed record LookBlockExpect(string? Block) : Expectation;

/// <summary>指定位置のブロックの ID。</summary>
public sealed record BlockAtExpect(WorldPos Pos, string Block) : Expectation;

/// <summary>箱（From から To まで、両端を含む）の中で、Block と同じブロックの数が Count と等しい（構造物の配置の数を確かめる。#390）。</summary>
public sealed record BlockCountExpect(WorldPos From, WorldPos To, string Block, int Count) : Expectation;

/// <summary>指定位置のブロックの状態名。</summary>
public sealed record StateAtExpect(WorldPos Pos, string State) : Expectation;

/// <summary>プレイヤーの目の位置が From〜To の箱の中にある。</summary>
public sealed record PlayerInExpect(WorldPoint From, WorldPoint To) : Expectation;

/// <summary>飛行中かどうか。</summary>
public sealed record FlyingExpect(bool Value) : Expectation;

/// <summary>画面高さに対する帯。0..1、Top &lt; Bottom。</summary>
public readonly record struct Band(double Top, double Bottom);

/// <summary>閉区間 [Min, Max]。</summary>
public readonly record struct Range(double Min, double Max);

/// <summary>ワールド座標の点。</summary>
public readonly record struct WorldPoint(double X, double Y, double Z);

/// <summary>帯 A の平均輝度 − 帯 B の平均輝度 が MinDelta 以上。</summary>
public sealed record BandLuminanceDeltaExpect(Band A, Band B, double MinDelta) : Expectation;

/// <summary>(青 − 赤) の帯 A − 帯 B が MinDelta 以上。</summary>
public sealed record BandBlueRedDeltaExpect(Band A, Band B, double MinDelta) : Expectation;

/// <summary>全画面の平均色（各チャンネル 0..255）と彩度（0..1）が範囲内。</summary>
public sealed record ImageMeanColorExpect(Range R, Range G, Range B, Range Saturation) : Expectation;

/// <summary>5x5 窓の輝度の比 lum(A)/lum(B) が Min 以上・Max 以下。Min / Max は少なくとも一方。</summary>
public sealed record PointLuminanceRatioExpect(WorldPoint A, WorldPoint B, double? Min, double? Max) : Expectation;

/// <summary>|near−Fog| − |far−Fog| が MinGain 以上（RGB のユークリッド距離）。</summary>
public sealed record PointFogDistanceExpect(WorldPoint Near, WorldPoint Far, double MinGain) : Expectation;

/// <summary>At の画素を中心とした (2 × Half + 1) 四方の窓の輝度の標準偏差が MinStdDev 以上（模様の有無）。</summary>
public sealed record RegionVariationExpect(WorldPoint At, int Half, double MinStdDev) : Expectation;

/// <summary>
/// 今の撮影と、前の撮影 Against の画素の差。Region（x0,y0,x1,y1 を画面の 0..1 の割合）の中で
/// いずれかのチャンネルの差が Tolerance を超える画素の割合が Min 以上・Max 以下。Min / Max は少なくとも一方。
/// </summary>
public sealed record FrameDiffRatioExpect(string Against, double[] Region, int Tolerance, double? Min, double? Max) : Expectation;

/// <summary>Shore の 5x5 窓の輝度 − Center の 5x5 窓の輝度 が MinDelta 以上（岸の泡の明るさ）。</summary>
public sealed record PointFoamBrightnessExpect(WorldPoint Shore, WorldPoint Center, double MinDelta) : Expectation;

/// <summary>A と B の 5x5 窓の平均 RGB のユークリッド距離が Min 以上・Max 以下。Min / Max は少なくとも一方。</summary>
public sealed record PointColorDistanceExpect(WorldPoint A, WorldPoint B, double? Min, double? Max) : Expectation;

/// <summary>(青 − 赤) の A の 5x5 窓 − B の 5x5 窓 が MinDelta 以上（水の深さの色の差）。</summary>
public sealed record PointBlueRedDeltaExpect(WorldPoint A, WorldPoint B, double MinDelta) : Expectation;
