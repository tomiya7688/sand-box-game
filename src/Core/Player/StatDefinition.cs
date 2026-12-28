namespace SandBox.Core;

/// <summary>
/// 数値（stat）の時間による変化。<see cref="Every"/> ティックごとに <see cref="Add"/> を加える。
/// <see cref="When"/> があれば、その条件を満たすときだけ加える（条件は Condition の任意の種類）。
/// </summary>
public sealed record StatChange(int Every, int Add, Condition? When);

/// <summary>
/// 数値（stat）の定義。値は <see cref="Min"/> から <see cref="Max"/> の範囲で、<see cref="Initial"/> から始まる。
/// <see cref="RespawnAfter"/> を持つ数値は、値が <see cref="Min"/> 以下になると倒れ、その tick 数の後に復帰する。
/// </summary>
public sealed record StatDefinition(string Id, string? Label, int Min, int Max, int Initial, IReadOnlyList<StatChange> Change, int? RespawnAfter);
