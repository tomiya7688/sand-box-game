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
    public static RayHit? Cast(World world, Vec3 origin, Vec3 direction, float maxDistance, Func<ushort, bool> isSolid)
    {
        float len = MathF.Sqrt(direction.X * direction.X + direction.Y * direction.Y + direction.Z * direction.Z);
        // NaN・ゼロベクトル・無限大の方向は「当たりなし」にする（#152）。
        // 無限大・NaN の最大距離と、有限でない始点も「当たりなし」にする（無限ループと不定の Floor を防ぐ）。
        if (float.IsNaN(len) || len == 0f || !float.IsFinite(len) || maxDistance <= 0f || !float.IsFinite(maxDistance)) return null;
        if (!float.IsFinite(origin.X) || !float.IsFinite(origin.Y) || !float.IsFinite(origin.Z)) return null;
        float dx = direction.X / len, dy = direction.Y / len, dz = direction.Z / len;

        int x = (int)MathF.Floor(origin.X);
        int y = (int)MathF.Floor(origin.Y);
        int z = (int)MathF.Floor(origin.Z);

        if (isSolid(world.GetBlock(new WorldPos(x, y, z))))
        {
            var p = new WorldPos(x, y, z);
            return new RayHit(p, p);
        }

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
                t = tMaxX; x += stepX; tMaxX += tDeltaX;
            }
            else if (tMaxY <= tMaxZ)
            {
                t = tMaxY; y += stepY; tMaxY += tDeltaY;
            }
            else
            {
                t = tMaxZ; z += stepZ; tMaxZ += tDeltaZ;
            }

            if (t > maxDistance) return null;

            var cur = new WorldPos(x, y, z);
            if (isSolid(world.GetBlock(cur))) return new RayHit(cur, prev);
        }
    }

    private static float Boundary(float o, int cell, float d, int step)
    {
        if (step == 0) return float.PositiveInfinity;
        float next = step > 0 ? cell + 1 : cell;
        return (next - o) / d;
    }
}
