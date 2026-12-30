using SandBox.Core;
using Xunit;

namespace SandBox.Core.Tests;

// Issue #142: 保存して読み直すと、状態がメッセージ無しに消えないことを確かめる。
public class SaveRoundTripLossTests : IDisposable
{
    // c53f81d の親コミットの ChunkSerializer.Serialize の出力（(1,2,3) に test:stone を置き、East を持たせたチャンク）。
    // 版 4（版 3 から版番号だけ変わる。状態が無いので本文は同じ）
    private const string PreCommitBytes =
        "U0JDSAQAAAAAAAAAAAIAAAAIYmFzZTphaXIKdGVzdDpzdG9uZR+LCAAAAAAAAAPtzjENAAAIA7Dh3zQelhCeVkETgCvzHQAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAEoLDF7IqQgAAgA=";

    private const string DroppedWarning = "チャンク {0} の向きを持たないブロックにある向きを 1 件捨てて保存しました。";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbg-loss-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    private static (BlockRegistry Reg, Chunk Chunk) Setup(bool hasFacing)
    {
        var shape = new BlockShape("g", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());
        var reg = new BlockRegistry();
        var def = new BlockDefinition("test:stone", true, new Color32(1, 1, 1));
        var id = reg.Register(hasFacing ? def with { Shape = shape } : def);
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(1, 2, 3, id);
        chunk.SetFacing(1, 2, 3, Facing.East);
        return (reg, chunk);
    }

    private sealed class EmptyGenerator : IWorldGenerator
    {
        public Chunk Generate(ChunkPos pos, long seed) => new(pos);
    }

    private static string Warning(Chunk chunk) => string.Format(DroppedWarning, chunk.Pos);

    [Fact]
    public void FacingOnFacingBlock_IsKept()
    {
        var (reg, chunk) = Setup(hasFacing: true);
        var serializer = new ChunkSerializer();
        var warnings = new List<string>();

        var result = serializer.Deserialize(serializer.Serialize(chunk, reg, warnings), chunk.Pos, reg);

        Assert.Empty(warnings);
        Assert.Equal(Facing.East, result.Chunk!.GetFacing(1, 2, 3));
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void FacingOnBlockWithoutFacing_WarnsAtSaveAndKeepsBytes()
    {
        var (reg, chunk) = Setup(hasFacing: false);
        var warnings = new List<string>();

        var bytes = new ChunkSerializer().Serialize(chunk, reg, warnings);

        Assert.Equal(new[] { Warning(chunk) }, warnings);
        // gzip の圧縮結果はプラットフォームの zlib 実装差で 1〜数バイト変わり得る（OS バイト含む）。
        // SBCH ヘッダー＋ブロック辞書の完全一致と、gzip 展開後のペイロード完全一致を検証する。
        var expected = Convert.FromBase64String(PreCommitBytes);
        var gzipMagic = new byte[] { 0x1F, 0x8B, 0x08 };
        var expectedGzip = expected.AsSpan().IndexOf(gzipMagic);
        var actualGzip = bytes.AsSpan().IndexOf(gzipMagic);
        Assert.True(expectedGzip >= 0 && actualGzip >= 0);
        Assert.Equal(expected[..expectedGzip], bytes[..actualGzip]);
        Assert.Equal(DecompressGzip(expected[expectedGzip..]), DecompressGzip(bytes[actualGzip..]));
    }

    private static byte[] DecompressGzip(byte[] gzipBytes)
    {
        using var input = new MemoryStream(gzipBytes);
        using var gz = new System.IO.Compression.GZipStream(input, System.IO.Compression.CompressionMode.Decompress);
        using var output = new MemoryStream();
        gz.CopyTo(output);
        return output.ToArray();
    }

    [Fact]
    public void Autosave_ReportsDroppedFacingAsWarning()
    {
        var (reg, chunk) = Setup(hasFacing: false);
        var world = new World(reg);
        world.AddChunk(chunk);
        chunk.SaveDirty = true;

        var result = new AutosaveRunner().Run(world, new WorldSaveService(_dir), reg, int.MaxValue);

        Assert.Empty(result.Failed);
        Assert.Null(result.Message);
        Assert.Equal(new[] { Warning(chunk) }, result.Warnings);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChunkManager_ReportsDroppedFacingAsWarning(bool unload)
    {
        var (reg, chunk) = Setup(hasFacing: false);
        var world = new World(reg);
        world.AddChunk(chunk);
        chunk.SaveDirty = true;
        var save = new WorldSaveService(_dir);
        var manager = new ChunkManager(world, new EmptyGenerator(), seed: 1, loadRadius: 0, save: save, registry: reg);
        var warnings = new List<string>();
        manager.OnSaveWarning += warnings.Add;

        var failed = unload ? manager.Update(new ChunkPos(5, 5), 0) : manager.SaveDirtyChunks(save, reg);

        Assert.Empty(failed);
        Assert.Equal(new[] { Warning(chunk) }, warnings);
    }
}
