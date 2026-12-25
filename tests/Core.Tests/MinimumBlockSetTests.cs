using SandBox.Core;

namespace Core.Tests;

/// <summary>最低限のブロック集合（mods/base）が、実の mods/base から読み込まれて登録されていることを確かめる。</summary>
public class MinimumBlockSetTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static (LoadReport report, BlockRegistry blocks) Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry()).LoadMods(RealModsRoot());
        return (report, blocks);
    }

    public static IEnumerable<object[]> MinimumBlockIds => new[]
    {
        new object[] { "base:planks" },
        new object[] { "base:stone" },
        new object[] { "base:dirt" },
        new object[] { "base:sand" },
        new object[] { "base:gravel" },
        new object[] { "base:clay" },
        new object[] { "base:grass" },
        new object[] { "base:leaves" },
        new object[] { "base:obsidian" },
        new object[] { "base:lava" },
        new object[] { "base:water" },
        new object[] { "base:glass" },
        new object[] { "base:wool" },
        new object[] { "base:iron_ore" },
        new object[] { "base:gold_ore" },
        new object[] { "base:copper_ore" },
        new object[] { "base:copper_block" },
        new object[] { "base:gold_block" },
    };

    [Theory]
    [MemberData(nameof(MinimumBlockIds))]
    public void MinimumBlock_IsRegistered(string id)
    {
        var (_, blocks) = Load();
        Assert.True(blocks.TryIdOf(id, out _), $"{id} が登録されていません");
    }

    [Fact]
    public void LavaIsNotTreatedAsWater()
    {
        var (_, blocks) = Load();
        Assert.True(blocks.TryIdOf("base:lava", out var id));
        Assert.False(blocks.Get(id).Liquid, "溶岩が液体（水として描画される）になっています");
    }

    [Fact]
    public void LavaIsOpaqueSolid()
    {
        var (_, blocks) = Load();
        Assert.True(blocks.TryIdOf("base:lava", out var id));
        var def = blocks.Get(id);
        Assert.True(def.IsOpaque, "溶岩が不透明になっていません（ほぼ見えなくなります）");
        Assert.False(def.Liquid, "溶岩が液体になっています");
    }
}
