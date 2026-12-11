namespace SandBox.Core;

/// <summary>ブロックの 6 方向。North=-Z, South=+Z, East=+X, West=-X。</summary>
public enum Direction : byte { North, East, South, West, Up, Down }

/// <summary>ブロックの水平な向き。</summary>
public enum Facing : byte { North = 0, East = 1, South = 2, West = 3 }

/// <summary>ブロック内（0〜1）の直方体。</summary>
public readonly record struct Box(Vec3 Min, Vec3 Max);

/// <summary>腕を描く条件。NeighborFacing が null なら向きは問わない。</summary>
public sealed record ArmCondition(string NeighborGroup, Direction Dir, Facing? NeighborFacing);

/// <summary>条件付きのパーツ。When が null なら常に描く。</summary>
public sealed record ShapeArm(ArmCondition? When, Box Part);

/// <summary>接続するブロックの形。</summary>
public sealed record BlockShape(string Group, bool HasFacing, Box Center, IReadOnlyList<ShapeArm> Arms);
