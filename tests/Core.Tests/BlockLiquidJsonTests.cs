using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class BlockLiquidJsonTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "blockliq_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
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
    public void Liquid_DefaultsToFalse()
    {
        var (_, blocks) = LoadTemp("{\"id\":\"t:w\",\"opaque\":false,\"color\":[1,2,3]}");
        Assert.True(blocks.TryIdOf("t:w", out var id));
        Assert.False(blocks.Get(id).Liquid);
    }

    [Fact]
    public void Liquid_TrueIsParsed_AndNotOpaque()
    {
        var (report, blocks) = LoadTemp("{\"id\":\"t:w\",\"opaque\":false,\"color\":[1,2,3],\"liquid\":true}");
        Assert.Empty(report.Warnings);
        Assert.True(blocks.TryIdOf("t:w", out var id));
        Assert.True(blocks.Get(id).Liquid);
        Assert.False(blocks.Get(id).IsOpaque);
    }

    [Fact]
    public void Liquid_WithoutOpaqueKey_IsNotOpaque()
    {
        var (report, blocks) = LoadTemp("{\"id\":\"t:w\",\"color\":[1,2,3],\"liquid\":true}");
        Assert.Empty(report.Warnings);
        Assert.True(blocks.TryIdOf("t:w", out var id));
        Assert.True(blocks.Get(id).Liquid);
        Assert.False(blocks.Get(id).IsOpaque);
    }

    [Fact]
    public void Liquid_NonBoolean_WarnsAndDropsBlock()
    {
        var (report, blocks) = LoadTemp("{\"id\":\"t:w\",\"color\":[1,2,3],\"liquid\":\"yes\"}");
        Assert.Single(report.Warnings);
        Assert.Contains("liquid が真偽値ではありません", report.Warnings[0]);
        Assert.False(blocks.TryIdOf("t:w", out _));
    }

    [Fact]
    public void Liquid_WithShape_WarnsAndDropsBlock()
    {
        var (report, blocks) = LoadTemp(
            "{\"id\":\"t:w\",\"opaque\":false,\"color\":[1,2,3],\"liquid\":true," +
            "\"shape\":{\"arms\":[]}}");
        Assert.Single(report.Warnings);
        Assert.Contains("liquid と shape は同時に指定できません", report.Warnings[0]);
        Assert.False(blocks.TryIdOf("t:w", out _));
    }

    [Fact]
    public void Liquid_WithOpaqueTrue_WarnsAndDropsBlock()
    {
        var (report, blocks) = LoadTemp("{\"id\":\"t:w\",\"opaque\":true,\"color\":[1,2,3],\"liquid\":true}");
        Assert.Single(report.Warnings);
        Assert.Contains("liquid と opaque: true は同時に指定できません", report.Warnings[0]);
        Assert.False(blocks.TryIdOf("t:w", out _));
    }
}
