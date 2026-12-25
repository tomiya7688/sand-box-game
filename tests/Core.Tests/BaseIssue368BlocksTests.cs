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

    [Fact]
    public void Issue368Blocks_LoadWithoutWarnings()
    {
        var (report, _) = Load();
        Assert.Empty(report.Warnings);
    }
}
