namespace SandBox.Core;

/// <summary>軸に沿った直方体（ワールド座標）。当たり判定に使う。</summary>
public readonly record struct Aabb(double MinX, double MinY, double MinZ, double MaxX, double MaxY, double MaxZ)
{
    /// <summary>触れているだけ（面が接する）は重なりに数えないための余白。</summary>
    public const double Epsilon = 1e-4;

    public Aabb Offset(double x, double y, double z) => new(MinX + x, MinY + y, MinZ + z, MaxX + x, MaxY + y, MaxZ + z);

    public bool Intersects(in Aabb o) =>
        MaxX > o.MinX + Epsilon && MinX < o.MaxX - Epsilon &&
        MaxY > o.MinY + Epsilon && MinY < o.MaxY - Epsilon &&
        MaxZ > o.MinZ + Epsilon && MinZ < o.MaxZ - Epsilon;
}

/// <summary>
/// ブロックの当たり判定（#283）。形は描画と同じ定義（shape）から作る。液体と collision: false のブロックは無い。
/// animation が姿勢を返すブロック（開いたドアなど）は、その姿勢で形を回した外接の箱にする。
/// 未読み込みのチャンクと高さ 0 より下は、通り抜けないように立方体とみなす。
/// </summary>
public sealed class BlockCollision
{
    private readonly World _world;
    private readonly Func<WorldPos, (AnimationDefinition Animation, float Time)?>? _animation;

    public BlockCollision(World world, Func<WorldPos, (AnimationDefinition Animation, float Time)?>? animation = null)
    {
        _world = world;
        _animation = animation;
    }

    private static readonly Box Cube = new(new Vec3(0, 0, 0), new Vec3(1, 1, 1));

    /// <summary>そのマスのチャンクが読み込み済みか。</summary>
    public bool IsLoaded(WorldPos p) => _world.GetChunk(p.Chunk) is not null;

    /// <summary>そのマスのブロックが上り下りできるか（はしご）。</summary>
    public bool IsClimbable(WorldPos p) =>
        p.Y >= 0 && p.Y < Chunk.Height && IsLoaded(p) && _world.Registry.GetOrMissing(_world.GetBlock(p)).Climbable;

    /// <summary>そのマスのブロックが液体か（落下ダメージを無くす。#467）。未読み込み・高さの外は偽。</summary>
    public bool IsLiquid(WorldPos p) =>
        p.Y >= 0 && p.Y < Chunk.Height && IsLoaded(p) && _world.Registry.GetOrMissing(_world.GetBlock(p)).Liquid;

    /// <summary>そのマスのブロックの落下の係数（fall_multiplier）。未読み込み・高さの外・空気は 1。</summary>
    public double FallMultiplier(WorldPos p) =>
        p.Y >= 0 && p.Y < Chunk.Height && IsLoaded(p) ? _world.Registry.GetOrMissing(_world.GetBlock(p)).FallMultiplier : 1.0;

    /// <summary>
    /// マス p のブロックの当たり判定を into に足す。箱はマスの外へ出ることがある（柵の高さ 1.5、開いたドア）ので、
    /// 呼ぶ側は調べる範囲の周りのマスも含める。
    /// </summary>
    public void Add(WorldPos p, List<Aabb> into)
    {
        if (p.Y >= Chunk.Height) return;
        if (p.Y < 0 || !IsLoaded(p)) { into.Add(At(Cube, p)); return; }
        var id = _world.GetBlock(p);
        if (id == PlaceableSlots.AirId) return;
        AddBlock(p, id, _world.GetFacing(p) ?? Facing.North, _animation?.Invoke(p), into);
    }

    /// <summary>ブロック id を向き facing で p に置くと、body に重なるか。</summary>
    public bool Overlaps(in Aabb body, WorldPos p, ushort id, Facing facing)
    {
        if (id == PlaceableSlots.AirId) return false;
        var boxes = new List<Aabb>();
        AddBlock(p, id, facing, null, boxes);
        foreach (var box in boxes)
            if (box.Intersects(body)) return true;
        return false;
    }

    private void AddBlock(WorldPos p, ushort id, Facing facing, (AnimationDefinition Animation, float Time)? animation, List<Aabb> into)
    {
        var def = _world.Registry.GetOrMissing(id);
        if (def.Liquid || !def.Collides) return;
        if (animation is { } a)
        {
            // 描画（AnimatedBlockNode）と同じく、固定のパーツを向きを含む姿勢で回す
            var pose = KeyframeSampler.Sample(a.Animation, a.Time, facing);
            foreach (var part in def.Shape is { } s ? ShapeResolver.StaticParts(s) : new[] { Cube })
                into.Add(At(Posed(part, pose), p));
            return;
        }
        if (def.Shape is not { } shape) { into.Add(At(Cube, p)); return; }
        foreach (var part in ShapeResolver.ResolveShape(_world, p, shape, facing, _world.Registry))
        {
            var box = def.CollisionHeight > 0f
                ? new Box(new Vec3(part.Min.X, 0f, part.Min.Z), new Vec3(part.Max.X, def.CollisionHeight, part.Max.Z))
                : part;
            into.Add(At(box, p));
        }
    }

    private static Aabb At(Box b, WorldPos p) =>
        new(p.X + (double)b.Min.X, p.Y + (double)b.Min.Y, p.Z + (double)b.Min.Z,
            p.X + (double)b.Max.X, p.Y + (double)b.Max.Y, p.Z + (double)b.Max.Z);

    // Godot の KeyframePlayer.Evaluate と同じ変換（拡大 → Z・X・Y の順の回転 → 向き、軸は Pivot）の外接箱
    private static Box Posed(Box part, AnimationPose pose)
    {
        double px = pose.Pivot.X - 0.5, py = pose.Pivot.Y - 0.5, pz = pose.Pivot.Z - 0.5;
        (double X, double Y, double Z) Yaw(double x, double y, double z) => RotateY(x, y, z, pose.YawDegrees);
        (double X, double Y, double Z) Basis(double x, double y, double z)
        {
            x *= pose.Scale.X; y *= pose.Scale.Y; z *= pose.Scale.Z;
            // Godot の Basis.FromEuler の既定（YXZ）: Z、X、Y の順に回す
            (x, y) = Rotate(x, y, pose.Rotation.Z);
            (y, z) = Rotate(y, z, pose.Rotation.X);
            (x, y, z) = RotateY(x, y, z, pose.Rotation.Y);
            return Yaw(x, y, z);
        }
        var pivot = Yaw(px, py, pz);
        var turned = Basis(px, py, pz);
        double ox = pose.Position.X + pivot.X - turned.X, oy = pose.Position.Y + pivot.Y - turned.Y, oz = pose.Position.Z + pivot.Z - turned.Z;
        double minX = double.MaxValue, minY = double.MaxValue, minZ = double.MaxValue;
        double maxX = double.MinValue, maxY = double.MinValue, maxZ = double.MinValue;
        for (int i = 0; i < 8; i++)
        {
            var q = Basis(((i & 1) == 0 ? part.Min.X : part.Max.X) - 0.5,
                ((i & 2) == 0 ? part.Min.Y : part.Max.Y) - 0.5,
                ((i & 4) == 0 ? part.Min.Z : part.Max.Z) - 0.5);
            double x = q.X + ox + 0.5, y = q.Y + oy + 0.5, z = q.Z + oz + 0.5;
            minX = Math.Min(minX, x); minY = Math.Min(minY, y); minZ = Math.Min(minZ, z);
            maxX = Math.Max(maxX, x); maxY = Math.Max(maxY, y); maxZ = Math.Max(maxZ, z);
        }
        // 90 度の回転の誤差を丸める
        static float R(double v) => (float)Math.Round(v, 4);
        return new Box(new Vec3(R(minX), R(minY), R(minZ)), new Vec3(R(maxX), R(maxY), R(maxZ)));
    }

    private static (double A, double B) Rotate(double a, double b, double degrees)
    {
        var r = degrees * Math.PI / 180;
        return (a * Math.Cos(r) - b * Math.Sin(r), a * Math.Sin(r) + b * Math.Cos(r));
    }

    private static (double X, double Y, double Z) RotateY(double x, double y, double z, double degrees)
    {
        var (rz, rx) = Rotate(z, x, degrees);
        return (rx, y, rz);
    }
}
