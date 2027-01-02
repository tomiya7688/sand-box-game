using SandBox.Core;
using Xunit;

namespace Core.Tests;

// ワールド読み込みの欠けた入力（空のフォルダ、存在しないフォルダ、位置として不正なファイル名）の振る舞いを確かめる。
// WorldSaveService.LoadChunk が読み込みの入口。一時フォルダは Dispose で削除する。
public sealed class WorldLoadEdgeTests : IDisposable
{
    private readonly string _root;

    public WorldLoadEdgeTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "sbtest-hload-" + Guid.NewGuid().ToString("N"));
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    [Fact]
    public void EmptyWorldFolder_LoadChunk_ReturnsNullWithoutCorruptOrWarnings()
    {
        Directory.CreateDirectory(_root);
        var reg = new BlockRegistry();

        var result = new WorldSaveService(_root).LoadChunk(new ChunkPos(0, 0), reg);

        Assert.Null(result.Chunk);
        Assert.False(result.Corrupt);
        Assert.Empty(result.Warnings);
        Assert.Empty(Directory.GetFiles(_root));
    }

    [Fact]
    public void MissingWorldFolder_LoadChunk_ReturnsNullAndDoesNotCreateFolder()
    {
        var missing = Path.Combine(_root, "does-not-exist");
        var reg = new BlockRegistry();

        var result = new WorldSaveService(missing).LoadChunk(new ChunkPos(3, -4), reg);

        Assert.Null(result.Chunk);
        Assert.False(result.Corrupt);
        Assert.Empty(result.Warnings);
        Assert.False(Directory.Exists(missing));
    }

    [Fact]
    public void InvalidChunkFileName_IsNotReadForAValidPosition()
    {
        // チャンク座標として読めない名前（"abc" は整数ではない）。位置 (0,0) の読み込みは、この別名のファイルに触れない
        Directory.CreateDirectory(_root);
        var bogus = Path.Combine(_root, "chunk_abc_0.sbch");
        var garbage = new byte[] { 0x00, 0x01, 0x02, 0x03 };
        File.WriteAllBytes(bogus, garbage);
        var reg = new BlockRegistry();

        var result = new WorldSaveService(_root).LoadChunk(new ChunkPos(0, 0), reg);

        Assert.Null(result.Chunk);
        Assert.False(result.Corrupt);
        Assert.Empty(result.Warnings);
        // 別名のファイルは読まれず、変更もされない（退避も削除もされない）
        Assert.Equal(garbage, File.ReadAllBytes(bogus));
        Assert.Single(Directory.GetFiles(_root));
    }
}
