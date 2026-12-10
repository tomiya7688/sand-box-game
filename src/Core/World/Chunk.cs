namespace SandBox.Core;

/// <summary>16x256x16 のブロックデータを保持するチャンク。</summary>
public sealed class Chunk
{
    public const int SizeXZ = 16;
    public const int Height = 256;

    private readonly ushort[] _blocks = new ushort[SizeXZ * Height * SizeXZ];

    public Chunk(ChunkPos pos)
    {
        Pos = pos;
        // 新規チャンクは再メッシュ・保存の対象とする
        MeshDirty = true;
        SaveDirty = true;
    }

    public ChunkPos Pos { get; }

    /// <summary>ライフサイクル状態（参考情報。挙動はフラグで決まる）。</summary>
    public ChunkState State { get; set; } = ChunkState.Generated;

    public bool MeshDirty { get; set; }
    public bool SaveDirty { get; set; }

    private static int Index(int lx, int y, int lz)
    {
        if ((uint)lx >= SizeXZ) throw new ArgumentOutOfRangeException(nameof(lx));
        if ((uint)y >= Height) throw new ArgumentOutOfRangeException(nameof(y));
        if ((uint)lz >= SizeXZ) throw new ArgumentOutOfRangeException(nameof(lz));
        return (y * SizeXZ + lz) * SizeXZ + lx;
    }

    public ushort Get(int lx, int y, int lz) => _blocks[Index(lx, y, lz)];

    /// <summary>ブロックを書き込む。ダーティフラグは呼び出し側（World）が管理する。</summary>
    public void Set(int lx, int y, int lz, ushort id) => _blocks[Index(lx, y, lz)] = id;
}
