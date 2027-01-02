using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

// Issue #206: Windows の予約名（con・nul・aux・prn・com1〜9・lpt1〜9）は絵の名前にできない。
// 保存も読み込みも一覧も、予約名を使わせない。
public class ArtReservedNameTests : IDisposable
{
    private readonly string _root;

    public ArtReservedNameTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "sandbox-art-reserved-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(TextureDir);
    }

    private string TextureDir => Path.Combine(_root, "mods", "base", "textures");

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Theory]
    [InlineData("con")]
    [InlineData("prn")]
    [InlineData("aux")]
    [InlineData("nul")]
    [InlineData("com1")]
    [InlineData("com9")]
    [InlineData("lpt1")]
    [InlineData("lpt9")]
    public void ReservedWindowsName_IsRejectedEverywhere(string name)
    {
        Assert.False(ArtNames.IsValid(name));
        Assert.NotNull(ArtNames.DescribeProblem(name));
    }

    [Theory]
    [InlineData("com10")]
    [InlineData("lpt0")]
    [InlineData("console")]
    [InlineData("aux2")]
    [InlineData("nul_1")]
    public void NamesThatOnlyLookLikeReservedOnes_AreStillValid(string name)
    {
        Assert.True(ArtNames.IsValid(name));
        Assert.Null(ArtNames.DescribeProblem(name));
    }

    [Fact]
    public void Save_ReservedName_IsRefusedWithoutWritingFiles()
    {
        // 名前が無効なら ArgumentException（ArtFileStore.Save の契約）。ファイルは何も作らない
        var store = new ArtFileStore(_root);
        Assert.Throws<ArgumentException>(() => store.Save("con", new ArtCanvas(16)));

        Assert.Empty(Directory.GetFiles(TextureDir));
    }

    [Fact]
    public void ListNames_IgnoresReservedNameFile()
    {
        File.WriteAllText(Path.Combine(TextureDir, "con.art.json"), "{}");
        File.WriteAllText(Path.Combine(TextureDir, "stone.art.json"), "{}");

        var names = new ArtFileStore(_root).ListNames();

        Assert.Equal(new[] { "stone" }, names);
    }
}
