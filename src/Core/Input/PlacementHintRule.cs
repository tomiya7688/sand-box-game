namespace SandBox.Core;

/// <summary>
/// 通常モードで「置く向き」を出すかの規則（#179）。実際に右クリックで置かれるときだけ出す。Godot 非依存。
/// 向きを持つブロックで、置き先があり、その先が操作（interact）の対象でなく、置けるときに限る。
/// </summary>
public static class PlacementHintRule
{
    public static bool ShowsFacing(bool hasFacing, bool hasPlaceTarget, bool interactTarget, bool canPlace) =>
        hasFacing && hasPlaceTarget && !interactTarget && canPlace;
}
