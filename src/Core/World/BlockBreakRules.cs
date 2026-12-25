namespace SandBox.Core;

/// <summary>ブロックを壊せるかの規則。世界の底（y=0）は壊せない（#410）。</summary>
public static class BlockBreakRules
{
    public const int FloorY = 0;

    public static bool CanBreak(int y) => y != FloorY;
}
