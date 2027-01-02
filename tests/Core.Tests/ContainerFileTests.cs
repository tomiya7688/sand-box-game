using System.Text;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>chests.json の形式（ContainerFile）。読み込み・保存・破損時の扱い（#69）。</summary>
public class ContainerFileTests
{
    private static string TempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sbg-container-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static byte[] Json(string s) => Encoding.UTF8.GetBytes(s);

    [Fact]
    public void RoundTrip_KeepsContents_AndSerializesDeterministically()
    {
        var store = new ContainerStore();
        store.TryDeposit(new WorldPos(3, 9, 4), "base:stone_item", 5, capacity: 100);
        store.TryDeposit(new WorldPos(-2, 1, 7), "base:planks_item", 2, capacity: 100);
        store.TryDeposit(new WorldPos(-2, 1, 7), "base:stone_item", 1, capacity: 100);

        var bytes = ContainerFile.Serialize(store);
        var back = ContainerFile.Parse(bytes, out var error);
        Assert.Null(error);
        Assert.NotNull(back);
        Assert.Equal(5, back!.Contents(new WorldPos(3, 9, 4))["base:stone_item"]);
        Assert.Equal(2, back.Contents(new WorldPos(-2, 1, 7))["base:planks_item"]);
        Assert.Equal(1, back.Contents(new WorldPos(-2, 1, 7))["base:stone_item"]);
        Assert.Equal(bytes, ContainerFile.Serialize(back));
    }

    [Fact]
    public void Parse_DropsZeroCounts_AndEmptyPositions()
    {
        var store = ContainerFile.Parse(Json("{\"version\":1,\"containers\":[{\"x\":0,\"y\":0,\"z\":0,\"items\":{\"base:a\":0}}]}"), out var error);
        Assert.Null(error);
        Assert.Equal(0, store!.NonEmptyCount);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{\"version\":2,\"containers\":[]}")]
    [InlineData("{\"containers\":[]}")]
    [InlineData("{\"version\":1,\"containers\":{}}")]
    [InlineData("{\"version\":1,\"containers\":[{\"x\":0,\"y\":256,\"z\":0,\"items\":{}}]}")]
    [InlineData("{\"version\":1,\"containers\":[{\"x\":0.5,\"y\":0,\"z\":0,\"items\":{}}]}")]
    [InlineData("{\"version\":1,\"containers\":[{\"x\":0,\"y\":0,\"z\":0,\"items\":{\"not an id\":1}}]}")]
    [InlineData("{\"version\":1,\"containers\":[{\"x\":0,\"y\":0,\"z\":0,\"items\":{\"base:a\":-1}}]}")]
    [InlineData("{\"version\":1,\"containers\":[{\"x\":0,\"y\":0,\"z\":0,\"items\":{\"base:a\":10000}}]}")]
    [InlineData("{\"version\":1,\"containers\":[{\"x\":0,\"y\":0,\"z\":0,\"items\":{}},{\"x\":0,\"y\":0,\"z\":0,\"items\":{}}]}")]
    public void Parse_RejectsInvalidFiles(string json)
    {
        Assert.Null(ContainerFile.Parse(Json(json), out var error));
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void Load_Missing_IsEmptyAndNotUnreadable()
    {
        var dir = TempDir();
        var result = ContainerFile.Load(Path.Combine(dir, ContainerFile.FileName));
        Assert.True(result.Store.IsEmpty(new WorldPos(0, 0, 0)));
        Assert.False(result.Unreadable);
        Assert.Null(result.Warning);
    }

    [Fact]
    public void Load_Corrupt_MovesFileAside_AndKeepsItsBytes()
    {
        var dir = TempDir();
        var path = Path.Combine(dir, ContainerFile.FileName);
        File.WriteAllText(path, "{ broken");
        var result = ContainerFile.Load(path, new DateTime(2027, 1, 2, 3, 4, 5));

        Assert.False(result.Unreadable);
        Assert.Equal(0, result.Store.NonEmptyCount);
        Assert.False(File.Exists(path));
        var moved = Path.Combine(dir, ContainerFile.FileName + ".corrupt-20270102030405");
        Assert.True(File.Exists(moved));
        Assert.Equal("{ broken", File.ReadAllText(moved));
        Assert.Contains("退避先", result.Warning);
    }

    [Fact]
    public void Save_WritesFile_AndMarksStoreSaved()
    {
        var dir = TempDir();
        var path = Path.Combine(dir, ContainerFile.FileName);
        var store = new ContainerStore();
        store.TryDeposit(new WorldPos(1, 2, 3), "base:a", 4, capacity: 10);
        Assert.True(store.IsDirty);

        ContainerFile.Save(path, store);

        Assert.False(store.IsDirty);
        var back = ContainerFile.Load(path);
        Assert.Equal(4, back.Store.Contents(new WorldPos(1, 2, 3))["base:a"]);
    }
}
