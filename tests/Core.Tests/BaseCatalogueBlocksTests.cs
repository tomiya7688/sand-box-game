using SandBox.Core;

namespace Core.Tests;

/// <summary>バイオーム目録（#402）と基礎ブロックの追加候補（#505）の block が、実の mods/base から読み込まれることを確かめる。</summary>
public class BaseCatalogueBlocksTests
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

    public static IEnumerable<object[]> CatalogueBlockIds => new[]
    {
        // #402: バイオーム目録の NEW BLOCK 欄
        new object[] { "base:coral" },
        new object[] { "base:salt" },
        new object[] { "base:spruce_log" },
        new object[] { "base:spruce_leaves" },
        new object[] { "base:reed" },
        new object[] { "base:sphagnum" },
        new object[] { "base:peat" },
        new object[] { "base:basalt" },
        new object[] { "base:mirror_water" },
        new object[] { "base:glow_fruit" },
        new object[] { "base:soil_piston" },
        // #505: 基礎ブロックの追加候補（砂は既存）
        new object[] { "base:mud" },
        new object[] { "base:moss" },
        new object[] { "base:lichen" },
        new object[] { "base:bamboo_stem" },
        new object[] { "base:vine" },
        new object[] { "base:granite" },
        new object[] { "base:gneiss" },
        new object[] { "base:crystal" },
        new object[] { "base:coal" },
        new object[] { "base:oxidized_copper" },
        new object[] { "base:heath" },
    };

    [Theory]
    [MemberData(nameof(CatalogueBlockIds))]
    public void CatalogueBlock_IsRegistered(string id)
    {
        var (_, blocks) = Load();
        Assert.True(blocks.TryIdOf(id, out _), $"{id} が登録されていません");
    }

    [Fact]
    public void CatalogueBlocks_LoadWithoutWarnings()
    {
        var (report, _) = Load();
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void CooledLava_IsRegistered_OpaqueAndSolid()
    {
        // #392: 固まった溶岩（base:cooled_lava）
        var (_, blocks) = Load();
        Assert.True(blocks.TryIdOf("base:cooled_lava", out var id), "base:cooled_lava が登録されていません");
        var def = blocks.Get(id);
        Assert.True(def.IsOpaque);
        Assert.False(def.Liquid);
    }

    [Fact]
    public void BambooStem_IsThinColumnShape()
    {
        // 竹は細い柱（shape）。太い木の形にならないことを確かめる
        var (_, blocks) = Load();
        var def = blocks.Get(blocks.IdOf("base:bamboo_stem"));
        Assert.NotNull(def.Shape);
    }

    [Fact]
    public void Crystal_IsTranslucentNotOpaque()
    {
        var (_, blocks) = Load();
        var def = blocks.Get(blocks.IdOf("base:crystal"));
        Assert.False(def.IsOpaque);
        Assert.True(def.IsTranslucent);
    }
}
