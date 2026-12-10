namespace SandBox.Core;

/// <summary>中心チャンク周辺を読み込み、遠いチャンクを解放する。</summary>
public sealed class ChunkManager
{
    private readonly World _world;
    private readonly IWorldGenerator _generator;
    private readonly long _seed;
    private readonly int _loadRadius;

    public ChunkManager(World world, IWorldGenerator generator, long seed, int loadRadius = 8)
    {
        if (loadRadius < 0) throw new ArgumentOutOfRangeException(nameof(loadRadius));
        _world = world;
        _generator = generator;
        _seed = seed;
        _loadRadius = loadRadius;
    }

    /// <summary>チャンクを World から外す直前に、全ての対象チャンクについて呼ばれる。</summary>
    public event Action<Chunk>? OnUnloading;

    public void Update(ChunkPos center, int maxGeneratePerFrame)
    {
        // 半径内の未読込チャンクを、中心に近い順に予算の範囲で生成する
        var missing = new List<ChunkPos>();
        for (int dz = -_loadRadius; dz <= _loadRadius; dz++)
        for (int dx = -_loadRadius; dx <= _loadRadius; dx++)
        {
            var p = new ChunkPos(center.CX + dx, center.CZ + dz);
            if (_world.GetChunk(p) is null) missing.Add(p);
        }
        missing.Sort((a, b) => DistSq(a, center).CompareTo(DistSq(b, center)));

        int budget = Math.Max(0, maxGeneratePerFrame);
        for (int i = 0; i < missing.Count && i < budget; i++)
            _world.AddChunk(_generator.Generate(missing[i], _seed));

        // 半径外のチャンクを解放する（走査中に変更しないよう先に集める）
        var toUnload = new List<Chunk>();
        foreach (var c in _world.LoadedChunks)
            if (Math.Abs(c.Pos.CX - center.CX) > _loadRadius || Math.Abs(c.Pos.CZ - center.CZ) > _loadRadius)
                toUnload.Add(c);
        foreach (var c in toUnload)
        {
            OnUnloading?.Invoke(c);
            _world.RemoveChunk(c.Pos);
        }
    }

    /// <summary>
    /// SaveDirty のチャンクを保存する。成功したチャンクだけ SaveDirty が下りる。
    /// 保存で IOException / UnauthorizedAccessException が起きたチャンクは SaveDirty を残したまま
    /// 次のチャンクへ進み、失敗したチャンクの位置を一覧で返す（空なら全て成功）。ゲームは落とさない。
    /// maxChunks で1回の保存数を制限できる（残りは次回に持ち越す）。省略時は全件。
    /// </summary>
    public IReadOnlyList<ChunkPos> SaveDirtyChunks(WorldSaveService save, BlockRegistry registry, int maxChunks = int.MaxValue)
    {
        var failed = new List<ChunkPos>();
        // 走査中の変更を避けるため、対象を先に集める
        var targets = new List<Chunk>();
        foreach (var c in _world.LoadedChunks)
        {
            if (targets.Count >= maxChunks) break;
            if (c.SaveDirty) targets.Add(c);
        }
        foreach (var c in targets)
        {
            try { save.SaveChunk(c, registry); }
            catch (IOException) { failed.Add(c.Pos); }
            catch (UnauthorizedAccessException) { failed.Add(c.Pos); }
        }
        return failed;
    }

    private static long DistSq(ChunkPos a, ChunkPos b)
    {
        long dx = a.CX - b.CX, dz = a.CZ - b.CZ;
        return dx * dx + dz * dz;
    }
}
