namespace SandBox.Core;

/// <summary>
/// 置く位置の予告（半透明の箱）を出すかどうかの状態。Godot 非依存。
/// 既定はオン。切替キーで Toggle する。予告は表示だけで、当たり判定や保存データには関わらない。
/// </summary>
public sealed class PlacementPreview
{
    /// <summary>予告を出すなら true。</summary>
    public bool Enabled { get; private set; } = true;

    /// <summary>オンオフを切り替え、切り替え後の状態を返す。</summary>
    public bool Toggle()
    {
        Enabled = !Enabled;
        return Enabled;
    }
}
