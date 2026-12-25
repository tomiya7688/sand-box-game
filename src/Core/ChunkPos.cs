namespace SandBox.Core;

/// <summary>チャンク座標。</summary>
public readonly record struct ChunkPos(int CX, int CZ)
{
    /// <summary>ワールド座標から所属チャンクを求める。算術右シフトで床除算になる。</summary>
    public static ChunkPos FromWorld(WorldPos pos) => new(pos.X >> 4, pos.Z >> 4);

    /// <summary>このチャンクの原点（ローカル 0,0 のブロック）のワールド座標。Y は 0。int の範囲を超えるときは <see cref="System.OverflowException"/>。</summary>
    public WorldPos ToWorldOrigin() => new(checked(CX * WorldPos.ChunkSize), 0, checked(CZ * WorldPos.ChunkSize));
}
