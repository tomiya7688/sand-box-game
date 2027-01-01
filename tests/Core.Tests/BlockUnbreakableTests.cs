using SandBox.Core;
using Xunit;

namespace Core.Tests;

// block JSON の unbreakable: true は、壊す操作（空気にする SetBlock）を拒否する（Issue #68）
public class BlockUnbreakableTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "unbreak_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    private BlockRegistry LoadMod(params (string file, string json)[] blocks)
    {
        var dir = Path.Combine(_tmp, "m", "blocks");
        Directory.CreateDirectory(dir);
        foreach (var (file, json) in blocks) File.WriteAllText(Path.Combine(dir, file), json);
        var registry = new BlockRegistry();
        new ModLoader(registry, new ItemRegistry(), new LoadReport()).LoadMods(_tmp);
        return registry;
    }

    [Fact]
    public void Unbreakable_IsParsedAndDefaultsToFalse()
    {
        var registry = LoadMod(
            ("a.json", "{\"id\":\"m:wall\",\"color\":[1,2,3],\"unbreakable\":true}"),
            ("b.json", "{\"id\":\"m:dirt\",\"color\":[1,2,3]}"));
        Assert.True(registry.TryIdOf("m:wall", out var wall));
        Assert.True(registry.TryIdOf("m:dirt", out var dirt));
        Assert.True(registry.Get(wall).Unbreakable);
        Assert.False(registry.Get(dirt).Unbreakable);
    }

    [Fact]
    public void UnbreakableBlock_CannotBeBroken_BlockStays()
    {
        var registry = LoadMod(("a.json", "{\"id\":\"m:wall\",\"color\":[1,2,3],\"unbreakable\":true}"));
        Assert.True(registry.TryIdOf("m:wall", out var wall));
        var world = new World(registry);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var pos = new WorldPos(0, 5, 0);
        world.SetBlock(pos, wall);

        Assert.True(world.IsUnbreakable(pos));
        world.SetBlock(pos, 0);

        Assert.Equal(wall, world.GetBlock(pos));
    }

    [Fact]
    public void NormalBlock_StillBreaks()
    {
        var registry = LoadMod(
            ("a.json", "{\"id\":\"m:wall\",\"color\":[1,2,3],\"unbreakable\":true}"),
            ("b.json", "{\"id\":\"m:dirt\",\"color\":[1,2,3]}"));
        Assert.True(registry.TryIdOf("m:dirt", out var dirt));
        var world = new World(registry);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var pos = new WorldPos(0, 5, 0);
        world.SetBlock(pos, dirt);

        Assert.False(world.IsUnbreakable(pos));
        world.SetBlock(pos, 0);

        Assert.Equal(0, world.GetBlock(pos));
    }
}
