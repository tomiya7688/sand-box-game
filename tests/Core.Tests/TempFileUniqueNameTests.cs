using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #71（判断: 保存を直列にせず、一時ファイル名を保存ごとに一意にする）:
// 同じ正式な名前へ保存するとき、一時ファイルの名前が共有されると、同時の保存が互いの一時ファイルを壊す。
// 実際の同時実行は再現が不安定なので、別の保存が一時ファイルを開いたまま（排他で）いる状態を作って確かめる。
// 固定名の一時ファイルなら、その保存は開けずに失敗する。
public class TempFileUniqueNameTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbtmp71_" + Guid.NewGuid().ToString("N"));

    public TempFileUniqueNameTests()
    {
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    [Fact]
    public void SaveChunk_DoesNotShareTemporaryFileWithAnotherSaveOfSameChunk()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(1, 2, 3, stone);
        var canonical = Path.Combine(_dir, "chunk_0_0.sbch");

        // 固定名の一時ファイル（canonical + ".tmp"）を、別の保存が排他で開いている状態を作る
        using var otherSave = new FileStream(canonical + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None);

        var save = new WorldSaveService(_dir);
        save.SaveChunk(chunk, reg); // 共有の一時ファイルを使うと、ここで IOException になる

        Assert.True(File.Exists(canonical));
        var loaded = save.LoadChunk(new ChunkPos(0, 0), reg);
        Assert.False(loaded.Corrupt);
        Assert.Equal(stone, loaded.Chunk!.Get(1, 2, 3));
    }

    [Fact]
    public void SaveChunk_TemporaryNamesDifferPerSave()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(0, 0, 0, stone);
        var names = new List<string>();
        var save = new WorldSaveService(_dir, s => names.Add(((FileStream)s).Name));

        save.SaveChunk(chunk, reg);
        chunk.SaveDirty = true;
        save.SaveChunk(chunk, reg);

        Assert.Equal(2, names.Count);
        Assert.NotEqual(names[0], names[1]);
        Assert.All(names, n => Assert.EndsWith(".tmp", n));
    }

    [Fact]
    public void WorldInfoSave_DoesNotShareTemporaryFileWithAnotherSave()
    {
        var path = Path.Combine(_dir, "world.json");

        // 固定名の一時ファイル（world.json.tmp）を、別の保存が排他で開いている状態を作る
        using var otherSave = new FileStream(path + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None);

        var result = WorldInfoStore.Save(path, new WorldInfo(42, 1, 2, 3, 100));

        Assert.True(result.Ok, result.Error);
        Assert.True(File.Exists(path));
        Assert.Equal(new WorldInfo(42, 1, 2, 3, 100), WorldInfoStore.Load(path).Info);
    }
}
