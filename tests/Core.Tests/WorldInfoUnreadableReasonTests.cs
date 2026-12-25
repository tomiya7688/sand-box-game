using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 設計 §5.1「復旧待ち」: world.json を読めないワールドは、チャンクのファイルが無くても保存をすべて止め、直し方を案内する
public sealed class WorldInfoUnreadableReasonTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("unreadable").FullName;
    private string InfoPath => Path.Combine(_dir, "world.json");

    public void Dispose() => Directory.Delete(_dir, true);

    private void AssertRecoveryWait(WorldInfoLoadResult load)
    {
        Assert.Equal(WorldInfoLoadStatus.Unreadable, load.Status);
        Assert.False(string.IsNullOrWhiteSpace(load.Error));
        Assert.False(string.IsNullOrWhiteSpace(load.ChunkSaveRefusedReason));
        Assert.Contains("このセッションの変更は保存されない", load.ChunkSaveRefusedReason);
        Assert.Contains("直し方", load.ChunkSaveRefusedReason);
        // 新しいワールドとして扱わない
        Assert.NotEqual(WorldGenSelection.Terrain1, WorldGenSelection.Choose(load));
        Assert.False(load.MayWriteWorldInfo);

        // Main と同じつなぎ方で、定期保存・終了時・解放時のどの経路でもチャンクと world.json を書かない
        var before = Snapshot();
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(1, 1, 1)));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)) { SaveDirty = true });
        var save = new WorldSaveService(_dir) { SaveRefusedReason = load.ChunkSaveRefusedReason };
        var runner = new AutosaveRunner();
        var periodic = runner.Run(world, save, reg, int.MaxValue);
        Assert.Equal(load.ChunkSaveRefusedReason, periodic.Message);
        var exit = runner.Run(world, save, reg, int.MaxValue, retryGaveUp: true);
        Assert.Null(WorldInfoStore.SaveIfAllowed(InfoPath, load.Status, new WorldInfo(1, 0, 0, 0, 1), exit, runner.GaveUpCount));
        var manager = new ChunkManager(world, new FlatWorldStub(), 1, 0, save, reg);
        Assert.Equal(new[] { new ChunkPos(0, 0) }, manager.Update(new ChunkPos(9, 9), 0));
        Assert.Equal(before, Snapshot());
    }

    private sealed class FlatWorldStub : IWorldGenerator
    {
        public Chunk Generate(ChunkPos pos, long seed) => new(pos);
    }

    private string[] Snapshot() =>
        Directory.GetFiles(_dir).Order(StringComparer.Ordinal).Select(f => f + ":" + File.ReadAllText(f)).ToArray();

    [Theory]
    [InlineData("{ broken")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"Seed":1,"PlayerX":0,"PlayerY":0,"PlayerZ":0,"TickCount":-1}""")]
    public void Corrupt_IsBackedUp_AndReasonNamesBackup_EvenOnNextStart(string json)
    {
        File.WriteAllText(InfoPath, json);

        var load = WorldInfoStore.Load(InfoPath);

        Assert.NotNull(load.BackupPath);
        AssertRecoveryWait(load);
        Assert.Contains(load.BackupPath!, load.ChunkSaveRefusedReason);

        // 直されるまで、次回の起動も復旧待ちで、同じ退避先を案内する
        var next = WorldInfoStore.Load(InfoPath);
        AssertRecoveryWait(next);
        Assert.Contains(load.BackupPath!, next.ChunkSaveRefusedReason);
    }

    [Theory]
    [InlineData("""{"Seed":1,"Seed":2,"PlayerX":0,"PlayerY":0,"PlayerZ":0,"TickCount":0}""")]
    [InlineData("""{"Seed":1.5,"PlayerX":0,"PlayerY":0,"PlayerZ":0,"TickCount":0}""")]
    [InlineData("""{"Seed":1,"PlayerX":0,"PlayerY":0,"PlayerZ":0,"TickCount":1.5}""")]
    public void NotBackedUp_ReasonSaysFileIsStillInPlace(string json)
    {
        File.WriteAllText(InfoPath, json);

        var load = WorldInfoStore.Load(InfoPath);

        Assert.Null(load.BackupPath);
        AssertRecoveryWait(load);
        Assert.Contains($"元の場所のまま: {InfoPath}", load.ChunkSaveRefusedReason);
    }

    [Fact]
    public void ReadFailure_ReasonSaysFileIsStillInPlace()
    {
        File.WriteAllText(InfoPath, "{}");
        WorldInfoLoadResult load;
        // 排他で開いている間は IOException になる
        using (new FileStream(InfoPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            load = WorldInfoStore.Load(InfoPath);

        Assert.Null(load.BackupPath);
        AssertRecoveryWait(load);
        Assert.Contains($"元の場所のまま: {InfoPath}", load.ChunkSaveRefusedReason);
    }

    [Fact]
    public void MissingWithChunks_ReasonSaysThereIsNoBackup()
    {
        File.WriteAllText(Path.Combine(_dir, "chunk_5_5.sbch"), "x");

        var load = WorldInfoStore.Load(InfoPath);

        AssertRecoveryWait(load);
        Assert.Contains("退避ファイルは見つからない", load.ChunkSaveRefusedReason);
    }
}
