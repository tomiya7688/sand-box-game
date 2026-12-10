namespace SandBox.Core;

/// <summary>ワールド座標。ブロックの絶対位置を表す。</summary>
public readonly record struct WorldPos(int X, int Y, int Z)
{
    /// <summary>チャンクの一辺のブロック数（X・Z方向）。</summary>
    internal const int ChunkSize = 16;

    /// <summary>このブロックが属するチャンクの座標。</summary>
    public ChunkPos Chunk => ChunkPos.FromWorld(this);

    /// <summary>チャンク内のX座標（0〜15）。負の値でも非負になる。</summary>
    public int LocalX => X & (ChunkSize - 1);

    /// <summary>チャンク内のZ座標（0〜15）。負の値でも非負になる。</summary>
    public int LocalZ => Z & (ChunkSize - 1);
}
