using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class BlockMovableJsonTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "blockmov_" + Guid.NewGuid().ToString("N"));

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
    public void Movable_DefaultsToTrue()
    {
        var (_, blocks) = LoadTemp("{\"id\":\"m:b\",\"color\":[1,2,3]}");
        Assert.True(blocks.TryIdOf("m:b", out var id));
        Assert.True(blocks.Get(id).Movable);
    }

    [Fact]
    public void Movable_FalseIsParsed()
    {
        var (_, blocks) = LoadTemp("{\"id\":\"m:b\",\"color\":[1,2,3],\"movable\":false}");
        Assert.True(blocks.TryIdOf("m:b", out var id));
        Assert.False(blocks.Get(id).Movable);
    }

    [Fact]
    public void Movable_NonBoolean_WarnsAndDropsBlock()
    {
        var (report, blocks) = LoadTemp("{\"id\":\"m:b\",\"color\":[1,2,3],\"movable\":\"no\"}");
        Assert.Single(report.Warnings);
        Assert.Contains("movable", report.Warnings[0]);
        Assert.False(blocks.TryIdOf("m:b", out _));
    }
}
