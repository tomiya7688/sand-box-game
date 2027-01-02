using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>最終レビュー指摘（R36, R37, R39, R40, R41）の回帰テスト。</summary>
public class FinalReviewFixTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbfix_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    private static BlockRegistry MakeRegistry(out ushort stone, out ushort grass)
    {
        var reg = new BlockRegistry();
        stone = reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
        grass = reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0)));
        return reg;
    }

    // ---- R36: 解放前に SaveDirty チャンクを保存する ----

    [Fact]
    public void Unload_SavesEditedChunk_AndReloadSeesEdit()
    {
        var reg = MakeRegistry(out var stone, out _);
        var world = new World(reg);
        var save = new WorldSaveService(_dir);
        var gen = new PersistentWorldGenerator(save, reg, new FlatTerrainGenerator(reg, 8, FlatTestNames.Base));
        var mgr = new ChunkManager(world, gen, seed: 1, loadRadius: 1, save: save, registry: reg);
        mgr.Update(new ChunkPos(0, 0), 100);

        // 空中 (y=20) に石を置く。平地生成では空気の位置
        var edit = new WorldPos(3, 20, 4);
        world.SetBlock(edit, stone);

        var failed = mgr.Update(new ChunkPos(5, 0), 0);

        Assert.Empty(failed);
        Assert.Null(world.GetChunk(new ChunkPos(0, 0)));
        var path = Path.Combine(_dir, "chunk_0_0.sbch");
        Assert.True(File.Exists(path));
        var loaded = save.LoadChunk(new ChunkPos(0, 0), reg);
        Assert.False(loaded.Corrupt);
        Assert.Equal(stone, loaded.Chunk!.Get(3, 20, 4));
        // 編集していないチャンクは保存しない（R37）
        Assert.False(File.Exists(Path.Combine(_dir, "chunk_1_1.sbch")));

        // 別の World / ChunkManager で同じディレクトリから読み直しても編集が残る（R42）
        var world2 = new World(reg);
        var mgr2 = new ChunkManager(world2,
            new PersistentWorldGenerator(save, reg, new FlatTerrainGenerator(reg, 8, FlatTestNames.Base)), seed: 1, loadRadius: 1,
            save: save, registry: reg);
        mgr2.Update(new ChunkPos(0, 0), 100);
        Assert.Equal(stone, world2.GetBlock(edit));
        Assert.False(world2.GetChunk(new ChunkPos(0, 0))!.SaveDirty);
    }

    [Fact]
    public void Unload_SaveFailure_KeepsChunkLoaded_AndReportsIt()
    {
        var reg = MakeRegistry(out var stone, out _);
        var world = new World(reg);
        var save = new WorldSaveService(_dir, s =>
        {
            if (((FileStream)s).Name.Contains("chunk_0_0")) throw new IOException("injected");
        });
        var mgr = new ChunkManager(world, new FlatTerrainGenerator(reg, 8, FlatTestNames.Base), seed: 1, loadRadius: 1,
            save: save, registry: reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        world.SetBlock(new WorldPos(3, 20, 4), stone);
        var unloaded = new List<ChunkPos>();
        mgr.OnUnloading += c => unloaded.Add(c.Pos);

        var failed = mgr.Update(new ChunkPos(5, 0), 0);

        Assert.Equal(new[] { new ChunkPos(0, 0) }, failed);
        var kept = world.GetChunk(new ChunkPos(0, 0));
        Assert.NotNull(kept);
        Assert.True(kept!.SaveDirty);
        Assert.Equal(stone, kept.Get(3, 20, 4));
        Assert.DoesNotContain(new ChunkPos(0, 0), unloaded);
        Assert.False(File.Exists(Path.Combine(_dir, "chunk_0_0.sbch")));
        // 失敗していない他のチャンクは解放されている
        Assert.Null(world.GetChunk(new ChunkPos(1, 1)));
        Assert.Equal(8, unloaded.Count);
    }

    // ---- R37: 生成チャンクは SaveDirty=false。World.SetBlock だけが true にする ----

    [Fact]
    public void NewChunk_AndGeneratedChunks_AreNotSaveDirty()
    {
        var reg = MakeRegistry(out var stone, out _);
        Assert.False(new Chunk(new ChunkPos(0, 0)).SaveDirty);

        var gen = new PersistentWorldGenerator(new WorldSaveService(_dir), reg, new FlatTerrainGenerator(reg, 8, FlatTestNames.Base));
        var world = new World(reg);
        var mgr = new ChunkManager(world, gen, seed: 1, loadRadius: 1);
        mgr.Update(new ChunkPos(0, 0), 100);
        Assert.Equal(9, world.LoadedChunks.Count());
        Assert.All(world.LoadedChunks, c => Assert.False(c.SaveDirty));

        world.SetBlock(new WorldPos(1, 20, 1), stone);
        Assert.True(world.GetChunk(new ChunkPos(0, 0))!.SaveDirty);
        Assert.Equal(1, world.LoadedChunks.Count(c => c.SaveDirty));
    }

    [Fact]
    public void PersistentGenerator_ForcesFallbackChunkClean_EvenIfFallbackMarksDirty()
    {
        var reg = MakeRegistry(out _, out _);
        var gen = new PersistentWorldGenerator(new WorldSaveService(_dir), reg, new DirtyGenerator());
        Assert.False(gen.Generate(new ChunkPos(0, 0), 1).SaveDirty);
    }

    private sealed class DirtyGenerator : IWorldGenerator
    {
        public Chunk Generate(ChunkPos pos, long seed) => new(pos) { SaveDirty = true };
    }

    // ---- R39: world.json の Missing / Ok / Unreadable ----

    private string InfoPath => Path.Combine(_dir, "world.json");

    [Fact]
    public void WorldInfoLoad_Missing()
    {
        var r = WorldInfoStore.Load(InfoPath);
        Assert.Equal(WorldInfoLoadStatus.Missing, r.Status);
        Assert.Null(r.Info);
        Assert.Null(r.BackupPath);
    }

    [Fact]
    public void WorldInfoLoad_Ok()
    {
        WorldInfoStore.Save(InfoPath, new WorldInfo(42, 1, 2, 3, 100));
        var r = WorldInfoStore.Load(InfoPath);
        Assert.Equal(WorldInfoLoadStatus.Ok, r.Status);
        Assert.Equal(new WorldInfo(42, 1, 2, 3, 100), r.Info);
        Assert.Null(r.BackupPath);
        Assert.True(File.Exists(InfoPath));
    }

    [Fact]
    public void WorldInfoLoad_Corrupt_IsUnreadable_AndRenamedNotDeleted()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(InfoPath, "{ broken");
        var now = new DateTime(2026, 12, 10, 9, 8, 7);

        var r = WorldInfoStore.Load(InfoPath, now);

        Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
        Assert.Null(r.Info);
        var expected = InfoPath + ".corrupt-20261210090807";
        Assert.Equal(expected, r.BackupPath);
        Assert.False(File.Exists(InfoPath));
        Assert.True(File.Exists(expected));
        Assert.Equal("{ broken", File.ReadAllText(expected));
        Assert.NotNull(r.Error);
    }

    [Fact]
    public void WorldInfoLoad_JsonNull_IsUnreadable()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(InfoPath, "null");
        var r = WorldInfoStore.Load(InfoPath, new DateTime(2026, 1, 2, 3, 4, 5));
        Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
        Assert.True(File.Exists(InfoPath + ".corrupt-20260102030405"));
    }

    [Fact]
    public void WorldInfoLoad_Corrupt_TwiceInSameSecond_KeepsBothBackups()
    {
        Directory.CreateDirectory(_dir);
        var now = new DateTime(2026, 12, 10, 9, 8, 7);
        File.WriteAllText(InfoPath, "first");
        var a = WorldInfoStore.Load(InfoPath, now);
        File.WriteAllText(InfoPath, "second");
        var b = WorldInfoStore.Load(InfoPath, now);

        Assert.NotEqual(a.BackupPath, b.BackupPath);
        Assert.Equal("first", File.ReadAllText(a.BackupPath!));
        Assert.Equal("second", File.ReadAllText(b.BackupPath!));
    }

    // ---- R40: 警告の取り出しと上限 ----

    [Fact]
    public void DrainWarnings_ReturnsAndClears()
    {
        var reg = MakeRegistry(out _, out _);
        Directory.CreateDirectory(_dir);
        File.WriteAllBytes(Path.Combine(_dir, "chunk_0_0.sbch"), new byte[] { 1, 2, 3 });
        var gen = new PersistentWorldGenerator(new WorldSaveService(_dir), reg, new FlatTerrainGenerator(reg, 8, FlatTestNames.Base));

        gen.Generate(new ChunkPos(0, 0), 1);
        var first = gen.DrainWarnings();
        Assert.Single(first);
        Assert.Contains(new ChunkPos(0, 0).ToString(), first[0]);
        Assert.Empty(gen.DrainWarnings());

        // 解放後の再読み込みではもう一度警告が出る
        gen.Generate(new ChunkPos(0, 0), 1);
        Assert.Single(gen.DrainWarnings());
    }

    [Fact]
    public void Warnings_DuplicatesDropped_AndCappedAt100()
    {
        var reg = MakeRegistry(out _, out _);
        Directory.CreateDirectory(_dir);
        var gen = new PersistentWorldGenerator(new WorldSaveService(_dir), reg, new FlatTerrainGenerator(reg, 8, FlatTestNames.Base));

        // 同じ破損チャンクを繰り返し読み込んでも、未取り出しの警告は1件だけ
        File.WriteAllBytes(Path.Combine(_dir, "chunk_0_0.sbch"), new byte[] { 1 });
        for (int i = 0; i < 5; i++) gen.Generate(new ChunkPos(0, 0), 1);
        Assert.Single(gen.Warnings);
        gen.DrainWarnings();

        // 異なる破損チャンクを 150 個読み込む
        for (int i = 0; i < 150; i++)
            File.WriteAllBytes(Path.Combine(_dir, $"chunk_{i}_1.sbch"), new byte[] { 1 });
        for (int i = 0; i < 150; i++) gen.Generate(new ChunkPos(i, 1), 1);

        Assert.Equal(PersistentWorldGenerator.MaxPendingWarnings, gen.Warnings.Count);
        var drained = gen.DrainWarnings();
        // 上限 100 件 + 省略件数の要約 1 件
        Assert.Equal(PersistentWorldGenerator.MaxPendingWarnings + 1, drained.Count);
        Assert.Contains("50", drained[^1]);
        Assert.Empty(gen.DrainWarnings());
    }

    // ---- R41: 頂点法線 ----

    [Fact]
    public void Mesher_PlusXFace_HasNormalPlusX_AndNormalsMatchWinding()
    {
        var reg = MakeRegistry(out var stone, out _);
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(5, 5, 5, stone);
        world.AddChunk(chunk);

        var mesh = new ChunkMesher().Build(world, new ChunkPos(0, 0), reg);

        Assert.Equal(mesh.Vertices.Count, mesh.Normals.Count);
        // +X 面: 4 頂点すべてが x=6 の四角形
        int plusX = -1;
        for (int q = 0; q < mesh.Vertices.Count; q += 4)
            if (Enumerable.Range(q, 4).All(i => mesh.Vertices[i].X == 6f)) plusX = q;
        Assert.True(plusX >= 0);
        for (int i = plusX; i < plusX + 4; i++)
            Assert.Equal(new Vec3(1, 0, 0), mesh.Normals[i]);

        // 全ての面で、法線が (v1-v0)x(v2-v0) の向き（反時計回り、R25）と一致する
        for (int q = 0; q < mesh.Vertices.Count; q += 4)
        {
            var v0 = mesh.Vertices[q];
            var v1 = mesh.Vertices[q + 1];
            var v2 = mesh.Vertices[q + 2];
            float ax = v1.X - v0.X, ay = v1.Y - v0.Y, az = v1.Z - v0.Z;
            float bx = v2.X - v0.X, by = v2.Y - v0.Y, bz = v2.Z - v0.Z;
            var cross = new Vec3(ay * bz - az * by, az * bx - ax * bz, ax * by - ay * bx);
            var n = mesh.Normals[q];
            Assert.True(cross.X * n.X + cross.Y * n.Y + cross.Z * n.Z > 0);
            for (int i = q; i < q + 4; i++) Assert.Equal(n, mesh.Normals[i]);
        }
    }
}
