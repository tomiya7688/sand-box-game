namespace SandBox.Core;

/// <summary>
/// 確認用の検査が、ゲームの今の状態を読むための口。
/// 実装は Godot 側にあり、Core は値だけを受け取る。
/// </summary>
public interface IGameProbe
{
    /// <summary>設置するブロックの名前（"base:stone" など）。</summary>
    string SelectedBlock();

    /// <summary>視線の先のブロックの名前。何にも当たらなければ null。</summary>
    string? LookBlock();

    /// <summary>指定位置のブロックの名前。未読み込み・範囲外は null。</summary>
    string? BlockAt(WorldPos pos);

    /// <summary>指定位置のブロックの状態名。動きを持たない・未読み込みは null。</summary>
    string? StateAt(WorldPos pos);

    /// <summary>プレイヤーの目の位置。分からなければ null。</summary>
    Vec3? PlayerPosition() => null;

    /// <summary>飛行中か。分からなければ null。</summary>
    bool? Flying() => null;
}
