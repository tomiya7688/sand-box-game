using System;

namespace SandBox.Core;

/// <summary>視線が層の中心の高さを切るマス（高さ固定での置き先）と、その視点からの距離（ブロック単位）。</summary>
public readonly record struct LayerCrossing(WorldPos Cell, double Distance);

/// <summary>
/// 高さ固定（水平層ロック）の状態。固定した層（Y）の上だけに置く。Godot 非依存。
/// 既定は固定なし。切替キーは呼び出し側が Lock / Unlock を選ぶ。置く位置の決め方だけを持ち、当たり判定や保存データには関わらない。
/// </summary>
public sealed class LayerLock
{
    /// <summary>固定している層の Y。固定していなければ null。</summary>
    public int? Layer { get; private set; }

    public bool Enabled => Layer is not null;

    /// <summary>層 layer に固定する。すでに固定していれば、その層に移し替える。</summary>
    public void Lock(int layer) => Layer = layer;

    /// <summary>固定を解除する。固定していなければ何もしない。</summary>
    public void Unlock() => Layer = null;

    /// <summary>HUD の 1 行。固定していなければ null。</summary>
    public string? Describe() => Layer is int l ? $"高さ固定: 層 Y={l}" : null;

    /// <summary>
    /// G で切り替えた直後に上へ出す一言。固定したときは null。固定中の層 Y は Describe の行がヒント行に常に出すので、同じ内容を二重に出さない（#75）。
    /// 解除したときは「オフ」だけ出す。
    /// </summary>
    public static string? ToggleMessage(bool lockedAfter) => lockedAfter ? null : "高さ固定: オフ";

    /// <summary>
    /// 視点 origin から方向 dir へ進み、層 layer の中心の高さ（layer + 0.5）を切るマスを求める。
    /// dir は長さが 1 でなくてもよい（距離はブロック単位で返す）。
    /// 次の場合は null: 方向が水平（交わらない）、交点が視点の後ろ、距離が reach を超える、値が有限でない。
    /// 途中に他のブロックがあるかは、呼び出し側（Godot 層の視線判定）が決める。
    /// </summary>
    public static LayerCrossing? Crossing(Vec3 origin, Vec3 dir, int layer, double reach)
    {
        if (!IsFinite(origin) || !IsFinite(dir)) return null;
        if (Math.Abs(dir.Y) < 1e-9) return null;

        var length = Math.Sqrt((double)dir.X * dir.X + (double)dir.Y * dir.Y + (double)dir.Z * dir.Z);
        var t = (layer + 0.5 - origin.Y) / dir.Y;   // 方向の長さの単位での進み具合
        var distance = t * length;
        if (!(distance > 0) || distance > reach) return null;

        var x = origin.X + dir.X * t;
        var z = origin.Z + dir.Z * t;
        var cell = new WorldPos((int)Math.Floor(x), layer, (int)Math.Floor(z));
        return new LayerCrossing(cell, distance);
    }

    private static bool IsFinite(Vec3 v) =>
        float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}
