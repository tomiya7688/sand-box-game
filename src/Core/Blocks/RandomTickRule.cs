namespace SandBox.Core;

/// <summary>
/// ランダムティックの規則 1 つ（ブロック JSON の random_tick。#475, #350）。
/// Covered と Disconnected（どちらも省略可）が全部成り立つとき、Replace か Spread のどちらか一方を行う。
/// </summary>
public sealed record RandomTickRule(bool? Covered, DisconnectedCondition? Disconnected, string? Replace, SpreadRule? Spread);

/// <summary>
/// From のどれにも、Through のブロックだけをたどって Distance 歩以内でつながっていない（支えを失った）。
/// Through が null なら自分と同じブロックをたどる。
/// </summary>
public sealed record DisconnectedCondition(IReadOnlyList<string> From, IReadOnlyList<string>? Through, int Distance);

/// <summary>
/// 近くの Block を自分と同じブロックに変える。水平 ±Horizontal、上 Up、下 Down の範囲から Attempts 回選ぶ。
/// TargetCovered を指定すると、覆われ方が一致する先だけを変える。
/// </summary>
public sealed record SpreadRule(string Block, int Horizontal, int Up, int Down, int Attempts, bool? TargetCovered);
