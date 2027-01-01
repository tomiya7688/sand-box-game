namespace SandBox.Core;

/// <summary>レイが当たったブロックと、その設置先（当たった面の外側）。</summary>
public readonly record struct RayHit(WorldPos Block, WorldPos Adjacent);

/// <summary>ボクセルへのレイキャスト（Amanatides-Woo の DDA）。</summary>
public static class VoxelRaycast
{
    /// <summary>
    /// origin から direction 方向へ maxDistance まで進み、最初に isSolid を満たすブロックを返す。
    /// 当たらなければ null。direction がゼロベクトルの場合も null。
    ///
    /// 仕様判断（R6）: 始点がすでに固体ブロックの内部にある場合は、そのブロックを Block として返し、
    /// Adjacent は Block と同じ座標にする。呼び出し側は Adjacent == Block を
    /// 「設置不可」の合図として扱い、設置を拒否する（自分の体の中への設置を防ぐ）。
    /// </summary>
    /// <summary>
    /// cut が有効なら、断面で隠れたマスは空気として扱う（#76）。隠れたブロックは視線に当たらず、その中から始まった視線も当たらない。
    /// </summary>
    public static RayHit? Cast(World world, Vec3 origin, Vec3 direction, float maxDistance, Func<ushort, bool> isSolid, CutView? cut = null)
    {
        bool Solid(WorldPos p) => !(cut is not null && cut.Hides(p)) && isSolid(world.GetBlock(p));

        // 無限大・NaN の最大距離は「当たりなし」にする（無限ループを防ぐ）。
        if (!float.IsFinite(maxDistance)) return null;
        // NaN・無限大の方向成分と、有限でない始点は「当たりなし」にする（#152）。
        if (!float.IsFinite(direction.X) || !float.IsFinite(direction.Y) || !float.IsFinite(direction.Z)) return null;
        if (!float.IsFinite(origin.X) || !float.IsFinite(origin.Y) || !float.IsFinite(origin.Z)) return null;

        // 長さは最大成分で割ってから求める。二乗すると 1e-25 は 0 に、1e20 は無限大に丸まるため（#453）。
        float m = MathF.Max(MathF.Abs(direction.X), MathF.Max(MathF.Abs(direction.Y), MathF.Abs(direction.Z)));
        if (m == 0f) return null;
        float sx = direction.X / m, sy = direction.Y / m, sz = direction.Z / m;
        float len = MathF.Sqrt(sx * sx + sy * sy + sz * sz);
        float dx = sx / len, dy = sy / len, dz = sz / len;

        // 始点の座標が int の範囲外だと (int) への変換が不定になるため、範囲外は当たりなしにする（#453）。
        if (!FitsInt(origin.X) || !FitsInt(origin.Y) || !FitsInt(origin.Z)) return null;

        int x = (int)MathF.Floor(origin.X);
        int y = (int)MathF.Floor(origin.Y);
        int z = (int)MathF.Floor(origin.Z);

        // R6: 始点が固体の内部なら、最大距離によらずそのブロックを返す（#453）。
        if (Solid(new WorldPos(x, y, z)))
        {
            var p = new WorldPos(x, y, z);
            return new RayHit(p, p);
        }

        if (maxDistance <= 0f) return null;

        int stepX = Math.Sign(dx), stepY = Math.Sign(dy), stepZ = Math.Sign(dz);
        // 各軸で次のブロック境界に達するまでのレイ上の距離と、1ブロック進むごとの増分
        float tMaxX = Boundary(origin.X, x, dx, stepX), tDeltaX = stepX == 0 ? float.PositiveInfinity : 1f / MathF.Abs(dx);
        float tMaxY = Boundary(origin.Y, y, dy, stepY), tDeltaY = stepY == 0 ? float.PositiveInfinity : 1f / MathF.Abs(dy);
        float tMaxZ = Boundary(origin.Z, z, dz, stepZ), tDeltaZ = stepZ == 0 ? float.PositiveInfinity : 1f / MathF.Abs(dz);

        while (true)
        {
            var prev = new WorldPos(x, y, z);
            float t;
            if (tMaxX <= tMaxY && tMaxX <= tMaxZ)
            {
                t = tMaxX; if (!TryStep(ref x, stepX)) return null; tMaxX += tDeltaX;
            }
            else if (tMaxY <= tMaxZ)
            {
                t = tMaxY; if (!TryStep(ref y, stepY)) return null; tMaxY += tDeltaY;
            }
            else
            {
                t = tMaxZ; if (!TryStep(ref z, stepZ)) return null; tMaxZ += tDeltaZ;
            }

            if (t > maxDistance) return null;

            var cur = new WorldPos(x, y, z);
            if (Solid(cur)) return new RayHit(cur, prev);
        }
    }

    private static float Boundary(float o, int cell, float d, int step)
    {
        if (step == 0) return float.PositiveInfinity;
        // int の端（int.MaxValue）で +1 がラップしないよう double で計算する（#453）。
        double next = step > 0 ? (double)cell + 1 : cell;
        return (float)((next - o) / d);
    }

    /// <summary>セルの座標を 1 つ進める。int の範囲を出る場合は false（ワールドの外）。</summary>
    private static bool TryStep(ref int cell, int step)
    {
        long next = (long)cell + step;
        if (next < int.MinValue || next > int.MaxValue) return false;
        cell = (int)next;
        return true;
    }

    /// <summary>床の値が int の範囲に入るか（(int) キャストが安全か）。</summary>
    private static bool FitsInt(float v) => v >= -2147483648f && v < 2147483648f;
}
