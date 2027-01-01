using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// #277: 保存で I/O 例外（IOException）が出ても、
/// 解放（unload）と他のチャンクの保存は止まらない。失敗したチャンクは読み込んだまま残す。
/// 例外は writeHook（ファイルへ書く途中）から投げ、保存の本物の経路を通す。
/// </summary>
public class ChunkUnloadSaveExceptionTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbunload277_" + Guid.NewGuid().ToString("N"));
    private readonly BlockRegistry _reg = new();
    private readonly World _world;
    private readonly ushort _stone;

    public ChunkUnloadSaveExceptionTests()
    {
        Directory.CreateDirectory(_dir);
        _stone = _reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        _reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
        _reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0)));
        _world = new World(_reg);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    // 保存の途中で、I/O 例外を投げるセーブサービス（想定内の失敗）
    private WorldSaveService FailingSave() => new WorldSaveService(_dir, s =>
    {
        if (((FileStream)s).Name.Contains("chunk_0_0")) throw new IOException("injected");
    });

    [Fact]
    public void Update_IoSaveException_DoesNotStopUnload()
    {
        var save = FailingSave();
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8, FlatTestNames.Base), seed: 1, loadRadius: 1,
            save: save, registry: _reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.SetBlock(new WorldPos(3, 20, 4), _stone); // チャンク (0,0) を編集済みにする

        // 中心を遠くへ移す。(0,0) は保存に失敗するが、他の範囲外チャンクは解放されるべき
        var failed = mgr.Update(new ChunkPos(10, 0), 0);

        Assert.Contains(new ChunkPos(0, 0), failed);
        Assert.NotNull(_world.GetChunk(new ChunkPos(0, 0)));   // 失敗したので読み込んだまま残す
        Assert.True(_world.GetChunk(new ChunkPos(0, 0))!.SaveDirty);
        Assert.Null(_world.GetChunk(new ChunkPos(1, 0)));      // 他の範囲外チャンクは解放される
    }

    [Fact]
    public void SaveDirtyChunks_IoSaveException_ReportsFailureAndContinues()
    {
        var save = FailingSave();
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8, FlatTestNames.Base), seed: 1, loadRadius: 1,
            save: save, registry: _reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.SetBlock(new WorldPos(3, 20, 4), _stone); // (0,0) は失敗する
        _world.SetBlock(new WorldPos(20, 20, 4), _stone); // (1,0) は保存に成功するはず

        var failed = mgr.SaveDirtyChunks(save, _reg);

        Assert.Contains(new ChunkPos(0, 0), failed);
        Assert.True(_world.GetChunk(new ChunkPos(0, 0))!.SaveDirty);
        Assert.False(_world.GetChunk(new ChunkPos(1, 0))!.SaveDirty);
    }

    // 形式で保存できない動きの状態（状態名が空）を入れて、ChunkSerializer の拒否を本物の経路で起こす（#445）
    private void MakeNotSavable(ChunkPos pos) =>
        _world.GetChunk(pos)!.SetBehaviorState(3, 20, 4, new BlockBehaviorState("", 0, false, 0));

    [Fact]
    public void Update_NotSavableChunk_DoesNotStopUnloadAndReportsFailure()
    {
        var reported = new List<(ChunkPos Pos, Exception Error)>();
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8, FlatTestNames.Base), seed: 1, loadRadius: 1,
            save: new WorldSaveService(_dir), registry: _reg);
        mgr.OnSaveFailed += (p, e) => reported.Add((p, e));
        mgr.Update(new ChunkPos(0, 0), 100);
        MakeNotSavable(new ChunkPos(0, 0));

        var failed = mgr.Update(new ChunkPos(10, 0), 0);

        Assert.Contains(new ChunkPos(0, 0), failed);
        Assert.NotNull(_world.GetChunk(new ChunkPos(0, 0)));    // 保存できないので読み込んだまま残す
        Assert.Null(_world.GetChunk(new ChunkPos(1, 0)));       // 他の範囲外チャンクは解放される
        var single = Assert.Single(reported);
        Assert.Equal(new ChunkPos(0, 0), single.Pos);
        Assert.IsType<ChunkNotSavableException>(single.Error);
    }

    [Fact]
    public void SaveDirtyChunks_NotSavableChunk_ReportsFailureAndContinues()
    {
        var reported = new List<(ChunkPos Pos, Exception Error)>();
        var save = new WorldSaveService(_dir);
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8, FlatTestNames.Base), seed: 1, loadRadius: 1,
            save: save, registry: _reg);
        mgr.OnSaveFailed += (p, e) => reported.Add((p, e));
        mgr.Update(new ChunkPos(0, 0), 100);
        MakeNotSavable(new ChunkPos(0, 0));                      // (0,0) は保存できない
        _world.SetBlock(new WorldPos(20, 20, 4), _stone);        // (1,0) は保存に成功するはず

        var failed = mgr.SaveDirtyChunks(save, _reg);

        Assert.Contains(new ChunkPos(0, 0), failed);
        Assert.True(_world.GetChunk(new ChunkPos(0, 0))!.SaveDirty);
        Assert.False(_world.GetChunk(new ChunkPos(1, 0))!.SaveDirty);
        var single = Assert.Single(reported);
        Assert.Equal(new ChunkPos(0, 0), single.Pos);
        Assert.IsType<ChunkNotSavableException>(single.Error);
    }

    [Fact]
    public void SaveDirtyChunks_ProgrammingError_PropagatesInsteadOfBeingSwallowed()
    {
        // #371: ArgumentException の派生（範囲外）はバグなので、チャンク単位の失敗として握りつぶさず伝える
        var save = new WorldSaveService(_dir);
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8, FlatTestNames.Base), seed: 1, loadRadius: 1,
            save: save, registry: _reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.GetChunk(new ChunkPos(0, 0))!.BehaviorStates[-1] = new BlockBehaviorState("closed", 0, false, 0);
        _world.GetChunk(new ChunkPos(0, 0))!.SaveDirty = true;

        Assert.Throws<ArgumentOutOfRangeException>(() => mgr.SaveDirtyChunks(save, _reg));
    }

    [Fact]
    public void RemoveChunk_DropsItsBehaviorPositionsFromActiveSet()
    {
        // #277: チャンクを外したあとも、その位置が有効な動き集合に残ると毎ティック複製される
        var reg = new BlockRegistry();
        var door = reg.Register(new BlockDefinition("m:door", true, new Color32(1, 1, 1), "m:d"));
        var def = new BehaviorDefinition("m:d", "closed", new Dictionary<string, StateDefinition>
        {
            ["closed"] = new(null, null, new List<Transition>()),
        });
        var world = new World(reg);
        var active = new ActiveBehaviorSet();
        world.BindBehaviors(new Dictionary<ushort, BehaviorDefinition> { [door] = def }, active);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var pos = new WorldPos(4, 10, 4);
        world.SetBlock(pos, door);
        Assert.True(active.Contains(pos));

        world.RemoveChunk(new ChunkPos(0, 0));

        Assert.False(active.Contains(pos));
        Assert.Empty(active.Positions);
    }
}
