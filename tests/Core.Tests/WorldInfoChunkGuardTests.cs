using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #396: world.json が無い・読めないのにチャンクのファイルがある場合、別の Seed の地形でチャンクを上書きしない
public class WorldInfoChunkGuardTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "guard-" + Guid.NewGuid().ToString("N"));
    private string WorldJson => Path.Combine(_dir, "world.json");
    private string ChunkFile => Path.Combine(_dir, "chunk_0_0.sbch");
    private static readonly byte[] Original = { 1, 2, 3, 4 };

    public WorldInfoChunkGuardTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static (BlockRegistry, World) DirtyWorld()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(1, 1, 1)));
        var world = new World(reg);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)) { SaveDirty = true });
        world.AddChunk(new Chunk(new ChunkPos(1, 0)) { SaveDirty = true });
        return (reg, world);
    }

    private WorldSaveService Startup(out WorldInfoLoadResult load)
    {
        load = WorldInfoStore.Load(WorldJson);
        return new WorldSaveService(_dir) { SaveRefusedReason = load.ChunkSaveRefusedReason };
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{ broken")]
    [InlineData("{\"Seed\": 1.5}")]
    public void MissingOrUnreadable_WithChunkFiles_WritesNothing_AndReportsReason(string? worldJson)
    {
        File.WriteAllBytes(ChunkFile, Original);
        if (worldJson != null) File.WriteAllText(WorldJson, worldJson);
        var save = Startup(out var load);
        var (reg, world) = DirtyWorld();
        var runner = new AutosaveRunner(maxConsecutiveFailures: 1);

        var result = runner.Run(world, save, reg, int.MaxValue);

        Assert.Equal(WorldInfoLoadStatus.Unreadable, load.Status);
        Assert.False(load.MayWriteWorldInfo);
        Assert.NotNull(result.Message);
        Assert.Contains("チャンクの保存を止めている", result.Message);
        Assert.Contains("world.json", result.Message);
        // 保存を試していないので、失敗回数にも数えない（「ディスクの空き」の文にならない）
        Assert.Empty(result.Failed);
        Assert.Equal(0, runner.GaveUpCount);
        Assert.Equal(Original, File.ReadAllBytes(ChunkFile));
        Assert.False(File.Exists(Path.Combine(_dir, "chunk_1_0.sbch")));
        Assert.All(world.LoadedChunks, c => Assert.True(c.SaveDirty));
    }

    [Fact]
    public void Refused_DirectSaveChunk_Throws_WithoutWriting()
    {
        File.WriteAllBytes(ChunkFile, Original);
        var save = Startup(out var load);
        var (reg, world) = DirtyWorld();

        var ex = Assert.Throws<IOException>(() => save.SaveChunk(world.LoadedChunks.First(), reg));

        Assert.Equal(load.ChunkSaveRefusedReason, ex.Message);
        Assert.Equal(Original, File.ReadAllBytes(ChunkFile));
    }

    [Fact]
    public void Refused_AtExit_SaysHowToQuit_AndNothingToSaveIsSilent()
    {
        File.WriteAllBytes(ChunkFile, Original);
        var save = Startup(out _);
        var (reg, world) = DirtyWorld();

        var exit = new AutosaveRunner().Run(world, save, reg, int.MaxValue, retryGaveUp: true);
        Assert.EndsWith("もう一度閉じると、保存せずに終了する。", exit.Message);

        var clean = new AutosaveRunner().Run(new World(reg), save, reg, int.MaxValue, retryGaveUp: true);
        Assert.Null(clean.Message);
    }

    [Fact]
    public void Missing_WithoutChunkFiles_SavesAsBefore()
    {
        var save = Startup(out var load);
        var (reg, world) = DirtyWorld();

        var result = new AutosaveRunner().Run(world, save, reg, int.MaxValue);

        Assert.Equal(WorldInfoLoadStatus.Missing, load.Status);
        Assert.Null(load.ChunkSaveRefusedReason);
        Assert.Null(result.Message);
        Assert.True(File.Exists(ChunkFile));
    }

    [Fact]
    public void Ok_WithChunkFiles_IsNotRefused()
    {
        File.WriteAllBytes(ChunkFile, Original);
        WorldInfoStore.Save(WorldJson, new WorldInfo(42, 1, 2, 3, 100));

        Startup(out var load);

        Assert.Null(load.ChunkSaveRefusedReason);
    }
}
