namespace SandBox.Core;

/// <summary>読み込み済みチャンクを管理し、ブロックの読み書きを提供する。</summary>
public sealed class World
{
    private readonly Dictionary<ChunkPos, Chunk> _chunks = new();

    public World(BlockRegistry registry) => Registry = registry;

    public BlockRegistry Registry { get; }

    public IEnumerable<Chunk> LoadedChunks => _chunks.Values;

    public Chunk? GetChunk(ChunkPos pos) => _chunks.TryGetValue(pos, out var c) ? c : null;

    public void AddChunk(Chunk chunk) => _chunks[chunk.Pos] = chunk;

    public bool RemoveChunk(ChunkPos pos) => _chunks.Remove(pos);

    /// <summary>未読込チャンクや高さ範囲外は Air(0) を返す。</summary>
    public ushort GetBlock(WorldPos p)
    {
        if (p.Y < 0 || p.Y >= Chunk.Height) return 0;
        var chunk = GetChunk(p.Chunk);
        return chunk is null ? (ushort)0 : chunk.Get(p.LocalX, p.Y, p.LocalZ);
    }

    public void SetBlock(WorldPos p, ushort id)
    {
        if (p.Y < 0 || p.Y >= Chunk.Height)
            throw new ArgumentOutOfRangeException(nameof(p), "Y は 0〜255 の範囲で指定する。");
        var cp = p.Chunk;
        var chunk = GetChunk(cp)
            ?? throw new InvalidOperationException($"チャンク {cp} は読み込まれていない。");

        int lx = p.LocalX, lz = p.LocalZ;
        chunk.Set(lx, p.Y, lz, id);
        chunk.MeshDirty = true;
        chunk.SaveDirty = true;

        // 境界のブロックなら、読み込み済みの隣接チャンクも再メッシュ対象にする
        if (lx == 0) MarkMeshDirty(new ChunkPos(cp.CX - 1, cp.CZ));
        if (lx == Chunk.SizeXZ - 1) MarkMeshDirty(new ChunkPos(cp.CX + 1, cp.CZ));
        if (lz == 0) MarkMeshDirty(new ChunkPos(cp.CX, cp.CZ - 1));
        if (lz == Chunk.SizeXZ - 1) MarkMeshDirty(new ChunkPos(cp.CX, cp.CZ + 1));
    }

    private void MarkMeshDirty(ChunkPos pos)
    {
        if (_chunks.TryGetValue(pos, out var n)) n.MeshDirty = true;
    }
}
