using SandBox.Core;

namespace Core.Tests;

/// <summary>Issue #368 で足した base の金属・布系ブロック（銀・白金・鉄ブロック・綿・布・絹）が、実の mods/base から読み込まれて登録され、警告が出ないことを確かめる。</summary>
public class BaseIssue368BlocksTests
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

    public static IEnumerable<object[]> Issue368BlockIds => new[]
    {
        new object[] { "base:silver_ore" },
        new object[] { "base:silver_block" },
        new object[] { "base:platinum_ore" },
        new object[] { "base:platinum_block" },
        new object[] { "base:iron_block" },
        new object[] { "base:cotton" },
        new object[] { "base:cloth" },
        new object[] { "base:silk" },
    };

    [Theory]
    [MemberData(nameof(Issue368BlockIds))]
    public void Issue368Block_IsRegistered(string id)
    {
        var (_, blocks) = Load();
        Assert.True(blocks.TryIdOf(id, out _), $"{id} が登録されていません");
    }

    [Theory]
    [InlineData("base:silver_ore", 150, 150, 156)]
    [InlineData("base:silver_block", 192, 198, 206)]
    [InlineData("base:platinum_ore", 112, 108, 104)]
    [InlineData("base:platinum_block", 226, 226, 220)]
    [InlineData("base:iron_block", 186, 182, 176)]
    [InlineData("base:cotton", 248, 246, 240)]
    [InlineData("base:cloth", 214, 206, 190)]
    [InlineData("base:silk", 240, 232, 214)]
    public void Issue368Block_HasJsonColor_AndIsOpaque(string id, byte r, byte g, byte b)
    {
        var (_, blocks) = Load();

        var def = blocks.Get(blocks.IdOf(id));
        Assert.True(def.IsOpaque);
        Assert.Equal(new Color32(r, g, b), def.Color);
    }

    [Fact]
    public void Issue368Blocks_LoadWithoutWarnings()
    {
        var (report, _) = Load();
        Assert.Empty(report.Warnings);
    }
}
