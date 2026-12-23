using SandBox.Core;

namespace Core.Tests;

/// <summary>
/// 頂点の位置を許容誤差つきで比べる（#28 方針 b で上面を 0.001 マス広げたため、
/// 上面を探すテストが完全一致で探せなくなった。許容は 0.01 マス: 広げ量より大きく、1 マスより十分小さい）。
/// </summary>
internal static class MeshNear
{
    public const float Tol = 0.01f;

    public static bool Near(Vec3 a, Vec3 b) =>
        MathF.Abs(a.X - b.X) <= Tol && MathF.Abs(a.Y - b.Y) <= Tol && MathF.Abs(a.Z - b.Z) <= Tol;
}
