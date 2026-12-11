using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class BlockTextureJsonTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "blocktex_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    private static string Json(string? textureEntry) =>
        "{\"id\":\"t:b\",\"color\":[1,2,3]" + (textureEntry is null ? "" : "," + textureEntry) + "}";

    [Fact]
    public void Omitted_TextureIsNull()
    {
        var def = BlockJson.Parse(Json(null), out _);
        Assert.NotNull(def);
        Assert.Null(def!.Texture);
    }

    [Fact]
    public void Grain_IsKept()
    {
        var def = BlockJson.Parse(Json("\"texture\":\"grain\""), out _);
        Assert.NotNull(def);
        Assert.Equal("grain", def!.Texture);
    }

    [Fact]
    public void NullTexture_SameAsOmitted()
    {
        var def = BlockJson.Parse(Json("\"texture\":null"), out _);
        Assert.NotNull(def);
        Assert.Null(def!.Texture);
    }

    [Theory]
    [InlineData("5")]
    [InlineData("true")]
    [InlineData("[]")]
    public void NonStringTexture_IsRejected(string value)
    {
        var def = BlockJson.Parse(Json("\"texture\":" + value), out var error);
        Assert.Null(def);
        Assert.Contains("texture", error);
    }

    private (LoadReport report, BlockRegistry blocks) LoadTemp(string json)
    {
        var dir = Path.Combine(_tmp, "m", "blocks");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "b.json"), json);
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report).LoadMods(_tmp);
        return (report, blocks);
    }

    [Fact]
    public void ModLoader_UnknownTexture_WarnsAndFallsBackToNull()
    {
        var (report, blocks) = LoadTemp(Json("\"texture\":\"marble\""));
        Assert.Single(report.Warnings);
        Assert.Contains("texture", report.Warnings[0]);
        Assert.True(blocks.TryIdOf("t:b", out var id));
        Assert.Null(blocks.Get(id).Texture);
    }

    [Fact]
    public void ModLoader_KnownTexture_NoWarning()
    {
        var (report, blocks) = LoadTemp(Json("\"texture\":\"blocks\""));
        Assert.Empty(report.Warnings);
        Assert.True(blocks.TryIdOf("t:b", out var id));
        Assert.Equal("blocks", blocks.Get(id).Texture);
    }
}
