using SandBox.Core;

namespace Core.Tests;

/// <summary>Issue #30: 建築用の基本ブロック 5 種（brick, sand, dirt, leaves, glass）が、実の mods/base から読み込まれることを確かめる。</summary>
public class BlockAdditionsTests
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

    [Theory]
    [InlineData("base:brick", true)]
    [InlineData("base:sand", true)]
    [InlineData("base:dirt", true)]
    [InlineData("base:leaves", false)]
    [InlineData("base:glass", false)]
    public void Block_IsRegistered_PlainAndHasExpectedOpacity(string name, bool expectedOpaque)
    {
        var (_, blocks) = Load();

        Assert.True(blocks.TryIdOf(name, out ushort id), $"{name} が登録されていません");
        var def = blocks.Get(id);
        Assert.Equal(expectedOpaque, def.IsOpaque);
        Assert.Null(def.Shape);
        Assert.False(def.Liquid);
    }

    [Fact]
    public void Block_Textures_MatchSpec()
    {
        var (_, blocks) = Load();

        Assert.Equal("blocks", blocks.Get(blocks.IdOf("base:brick")).Texture);
        Assert.Equal("grain", blocks.Get(blocks.IdOf("base:sand")).Texture);
        Assert.Equal("leafy", blocks.Get(blocks.IdOf("base:leaves")).Texture);

        var dirt = blocks.Get(blocks.IdOf("base:dirt")).Faces;
        Assert.NotNull(dirt);
        Assert.Equal("art:dirt", dirt!.Top);
        Assert.Equal("art:dirt", dirt.Side);
        Assert.Equal("art:dirt", dirt.Bottom);
    }

    [Fact]
    public void Block_NewMods_LoadWithoutWarnings()
    {
        var (report, _) = Load();
        Assert.Empty(report.Warnings);
    }
}
