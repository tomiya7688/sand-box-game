using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// #167: チャンク保存が失敗したら world.json を書かず、前の world.json を残す。
/// Main と同じ入口 SaveIfAllowed（中で SaveAfterChunks を呼ぶ。#160）を通す。
/// Main がその入口を呼ぶことは MainSaveGateWiringTests が確かめる。
/// </summary>
public class ChunkSaveFailureWorldInfoTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbworldinfo_" + Guid.NewGuid().ToString("N"));
    private string WorldJson => Path.Combine(_dir, "world.json");

    private readonly BlockRegistry _reg = new();
    private readonly World _world;
    private readonly WorldSaveService _save;
    private bool _failChunk;

    public ChunkSaveFailureWorldInfoTests()
    {
        Directory.CreateDirectory(_dir);
        var stone = _reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        _reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
        _reg.Register(new BlockDefinition("base:grass", true, new Color32(0, 200, 0)));
        _world = new World(_reg);
        _save = new WorldSaveService(_dir, s =>
        {
            if (_failChunk && ((FileStream)s).Name.Contains("chunk_0_0")) throw new IOException("injected");
        });
        var mgr = new ChunkManager(_world, new FlatTerrainGenerator(_reg, 8, FlatTestNames.Base), seed: 1, loadRadius: 1,
            save: _save, registry: _reg);
        mgr.Update(new ChunkPos(0, 0), 100);
        _world.SetBlock(new WorldPos(3, 20, 4), stone);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    // Main と同じく、起動時の読み込み結果を持ち、保存のたびに入口の SaveIfAllowed へ渡す
    private WorldInfoLoadStatus _loadStatus = WorldInfoLoadStatus.Missing;

    private void Startup() => _loadStatus = WorldInfoStore.Load(WorldJson).Status;

    // Main.SaveAll と同じ順で、チャンクを保存してから world.json を保存する
    private void SaveAll(AutosaveRunner runner, long tick)
    {
        var chunks = runner.Run(_world, _save, _reg, int.MaxValue);
        var info = new WorldInfo(1, 0, 0, 0, tick);
        WorldInfoStore.SaveIfAllowed(WorldJson, _loadStatus, info, chunks, runner.GaveUpCount);
    }

    private byte[] WritePreviousWorldJson()
    {
        Assert.True(WorldInfoStore.Save(WorldJson, new WorldInfo(1, 0, 0, 0, 100)).Ok);
        Startup();
        Assert.Equal(WorldInfoLoadStatus.Ok, _loadStatus);
        return File.ReadAllBytes(WorldJson);
    }

    [Fact]
    public void ChunkSaveFailed_WorldInfoNotWritten_PreviousWorldJsonKept()
    {
        var previous = WritePreviousWorldJson();
        _failChunk = true;

        SaveAll(new AutosaveRunner(), 200);

        Assert.Equal(previous, File.ReadAllBytes(WorldJson));
    }

    [Fact]
    public void GaveUpChunk_BlocksWorldInfo_UntilItIsSaved()
    {
        var previous = WritePreviousWorldJson();
        var runner = new AutosaveRunner(maxConsecutiveFailures: 1);
        _failChunk = true;
        SaveAll(runner, 200);
        Assert.Equal(1, runner.GaveUpCount);

        // 諦めたチャンクは再試行されず、今回の失敗は0件だが、world.json は書かない
        SaveAll(runner, 300);
        Assert.Equal(1, runner.GaveUpCount);
        Assert.Equal(previous, File.ReadAllBytes(WorldJson));

        // 後でそのチャンクの保存に成功したら、次の保存で world.json を書く
        _failChunk = false;
        _save.SaveChunk(_world.LoadedChunks.Single(c => c.Pos.Equals(new ChunkPos(0, 0))), _reg);
        SaveAll(runner, 400);
        Assert.Equal(0, runner.GaveUpCount);
        Assert.Equal(new WorldInfo(1, 0, 0, 0, 400), WorldInfoStore.Load(WorldJson).Info);
    }

    [Fact]
    public void UnreadableAtStartup_AllChunksSaved_WorldJsonBytesUnchanged()
    {
        File.WriteAllText(WorldJson, "{\"Seed\": 1.5}");
        Startup();
        Assert.Equal(WorldInfoLoadStatus.Unreadable, _loadStatus);
        // 読み込みで退避されるので、同じ場所に置き直して、書き換えられないことを見る
        File.WriteAllText(WorldJson, "{\"Seed\": 1.5}");
        var previous = File.ReadAllBytes(WorldJson);

        SaveAll(new AutosaveRunner(), 200);

        Assert.Equal(previous, File.ReadAllBytes(WorldJson));
    }

    [Fact]
    public void AllChunksSaved_WorldInfoIsWritten()
    {
        SaveAll(new AutosaveRunner(), 200);

        Assert.Equal(new WorldInfo(1, 0, 0, 0, 200), WorldInfoStore.Load(WorldJson).Info);
    }
}
