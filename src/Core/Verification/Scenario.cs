namespace SandBox.Core;

/// <summary>確認用の台本。初期状態を作り、操作と検査を順に並べたもの。</summary>
public sealed record Scenario(string Name, ScenarioSetup Setup, IReadOnlyList<ScenarioStep> Steps);

/// <summary>台本の初期状態。プレイヤーの位置と向き、置くブロックの一覧。</summary>
public sealed record ScenarioSetup(double PlayerX, double PlayerY, double PlayerZ, double YawDegrees, double PitchDegrees,
    IReadOnlyList<SetupBlock> Blocks);

/// <summary>初期状態で置くブロック。</summary>
public sealed record SetupBlock(string Block, WorldPos Pos, Facing Facing);

/// <summary>台本の 1 手。</summary>
public abstract record ScenarioStep;

/// <summary>キーを押す。HoldSeconds の間押し続ける。</summary>
public sealed record KeyStep(string Key, double HoldSeconds) : ScenarioStep;

/// <summary>マウスボタンを押す。Button は "left" または "right"。</summary>
public sealed record ClickStep(string Button) : ScenarioStep;

/// <summary>指定秒だけ待つ。</summary>
public sealed record WaitStep(double Seconds) : ScenarioStep;

/// <summary>画面を保存し、Expect の検査を行う。WithinSeconds の間は検査の成立を待つ。</summary>
public sealed record SnapStep(string Name, IReadOnlyList<Expectation> Expect, double WithinSeconds) : ScenarioStep;

/// <summary>SnapStep で検査する期待値。</summary>
public abstract record Expectation;

/// <summary>選択中のブロックの ID。</summary>
public sealed record SelectedBlockExpect(string Block) : Expectation;

/// <summary>視線の先のブロックの ID。Block が null なら何にも当たらないことを期待する。</summary>
public sealed record LookBlockExpect(string? Block) : Expectation;

/// <summary>指定位置のブロックの ID。</summary>
public sealed record BlockAtExpect(WorldPos Pos, string Block) : Expectation;

/// <summary>指定位置のブロックの状態名。</summary>
public sealed record StateAtExpect(WorldPos Pos, string State) : Expectation;
