namespace SandBox.Core;

/// <summary>ブロックの面の種類。法線の y 成分で決める（上、側面、下）。</summary>
public enum BlockFace { Top, Side, Bottom }

/// <summary>
/// 面ごとの texture（模様名か "art:&lt;name&gt;"）。null の面は、ブロックの <c>Texture</c> か既定の模様へ戻る。
/// </summary>
public sealed record BlockFaceTextures(string? Top, string? Side, string? Bottom)
{
    /// <summary>指定の面の texture（指定なしは null）。</summary>
    public string? For(BlockFace face) => face switch
    {
        BlockFace.Top => Top,
        BlockFace.Side => Side,
        BlockFace.Bottom => Bottom,
        _ => null,
    };
}
