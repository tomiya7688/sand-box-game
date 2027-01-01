namespace SandBox.Core;

/// <summary>
/// 範囲選択中（角 A を置いた後）の材料数の予告。狙いのマスが変わったときだけ数え直す（毎フレームの走査を防ぐ）。Godot 非依存。
/// 確定（角 B）した後の数は、呼び出し側が MaterialCount で数えて別に持つ。Reset で予告を消す。
/// </summary>
public sealed class MaterialPreview
{
    private WorldPos? _aim;

    /// <summary>いまの予告の 1 行。角 A が無い、または一度も数えていなければ null。</summary>
    public string? Line { get; private set; }

    /// <summary>
    /// 角 A と、いま狙っているマス aim から予告の行を返す。角 A が無ければ予告を消して null。
    /// 狙いが何にも当たらない（aim が null）ときは、直前の行を残す。狙いが前と同じなら数え直さない。
    /// </summary>
    public string? Update(World world, WorldPos? cornerA, WorldPos? aim)
    {
        if (cornerA is not { } a)
        {
            Reset();
            return null;
        }
        if (aim is not { } b) return Line;
        if (_aim == b && Line is not null) return Line;

        _aim = b;
        Line = MaterialCountText.Format(MaterialCount.Count(world, a, b));
        return Line;
    }

    /// <summary>予告を消す（角 A を置き直す、モードを切り替える、確定する）。</summary>
    public void Reset()
    {
        _aim = null;
        Line = null;
    }
}
