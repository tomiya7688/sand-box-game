using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// #198: 定期保存は1回に保存するチャンク数に上限があり（残りは次回へ）、world.json は毎回書く。
/// 上限で残ったダーティなチャンクがあるのに world.json だけ新しい TickCount で書くと、
/// 保存されたチャンクと world.json が食い違う。残りがある間は world.json を書かず、前の world.json を残す。
/// </summary>
public class SplitSaveConsistencyTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbsplit_" + Guid.NewGuid().ToString("N"));
    private string WorldJson => Path.Combine(_dir, "world.json");

    private readonly BlockRegistry _reg = new();
    private readonly World _world;
    private readonly WorldSaveService _save;

    public SplitSaveConsistencyTests()
    {
        Directory.CreateDirectory(_dir);
        _reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        _reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
        _reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0)));
        _world = new World(_reg);
        for (int i = 0; i < 3; i++) _world.AddChunk(new Chunk(new ChunkPos(i, 0)) { SaveDirty = true });
        _save = new WorldSaveService(_dir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    private long TickOnDisk() => WorldInfoStore.Load(WorldJson).Info!.TickCount;

    [Fact]
    public void CappedPeriodicSave_LeavingDirtyChunks_DoesNotWriteWorldJson()
    {
        // 前回の world.json（tick 100）を用意し、起動時の読み込み結果を持つ
        Assert.True(WorldInfoStore.Save(WorldJson, new WorldInfo(1, 0, 0, 0, 100)).Ok);
        var loadStatus = WorldInfoStore.Load(WorldJson).Status;
        var runner = new AutosaveRunner();

        // 1回に1件だけ保存する（上限）。残り2件はダーティなまま、失敗は無い
        var chunks = runner.Run(_world, _save, _reg, maxChunks: 1);
        Assert.Empty(chunks.Failed);
        Assert.Equal(2, _world.LoadedChunks.Count(c => c.SaveDirty));

        var result = WorldInfoStore.SaveIfAllowed(WorldJson, loadStatus, new WorldInfo(1, 0, 0, 0, 200), chunks, runner.GaveUpCount);

        // 残りが保存できていないのに tick 200 を書くと、ディスク上のチャンクと食い違う。書かずに前の値を残す
        Assert.NotNull(result);
        Assert.False(result!.Ok);
        Assert.Equal(100, TickOnDisk());
    }

    [Fact]
    public void PeriodicSaves_WorldJsonFollowsChunks_OnlyAfterAllDirtyChunksAreSaved()
    {
        Assert.True(WorldInfoStore.Save(WorldJson, new WorldInfo(1, 0, 0, 0, 100)).Ok);
        var loadStatus = WorldInfoStore.Load(WorldJson).Status;
        var runner = new AutosaveRunner();

        long tick = 100;
        for (int round = 1; round <= 3; round++)
        {
            tick += 100;
            var chunks = runner.Run(_world, _save, _reg, maxChunks: 1);
            WorldInfoStore.SaveIfAllowed(WorldJson, loadStatus, new WorldInfo(1, 0, 0, 0, tick), chunks, runner.GaveUpCount);

            bool anyDirty = _world.LoadedChunks.Any(c => c.SaveDirty);
            if (anyDirty)
                Assert.Equal(100, TickOnDisk()); // まだ残りがある間は前の world.json のまま
            else
                Assert.Equal(tick, TickOnDisk()); // 全部保存できた回だけ新しい tick を書く
        }

        Assert.DoesNotContain(_world.LoadedChunks, c => c.SaveDirty);
        Assert.Equal(400, TickOnDisk()); // 3 回目（tick 400）で全部保存できた
    }
}
