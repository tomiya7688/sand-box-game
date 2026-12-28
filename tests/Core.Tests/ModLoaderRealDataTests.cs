using SandBox.Core;

namespace Core.Tests;

/// <summary>リポジトリ直下の実 mods/ を読み、本体 mod のデータが警告なしで解決されることを確かめる。</summary>
public class ModLoaderRealDataTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static (LoadReport report, BlockRegistry blocks, ItemRegistry items, BehaviorRegistry behaviors, AnimationRegistry animations) Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var behaviors = new BehaviorRegistry();
        var animations = new AnimationRegistry();
        new ModLoader(blocks, items, report, behaviors, animations).LoadMods(RealModsRoot());
        return (report, blocks, items, behaviors, animations);
    }

    [Fact]
    public void RealMods_LoadWithoutWarnings()
    {
        var (report, _, _, _, _) = Load();
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void RealMods_DoorIsReadAsStateMachine()
    {
        var (_, blocks, _, behaviors, _) = Load();
        Assert.True(behaviors.TryGet("base:door", out var door));
        Assert.Equal("closed", door.Initial);
        Assert.Equal(new[] { "closed", "closing", "open", "opening" }, door.States.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());

        var closed = Assert.Single(door.States["closed"].Transitions);
        Assert.IsType<PlayerInteractCondition>(closed.When);
        Assert.Equal("opening", closed.To);
        Assert.Null(door.States["closed"].Animation);

        Assert.Equal("base:door_open", door.States["opening"].Animation);
        var opening = Assert.Single(door.States["opening"].Transitions);
        Assert.Equal(new TimerCondition(20), opening.When);
        Assert.Equal("open", opening.To);

        var open = Assert.Single(door.States["open"].Transitions);
        Assert.IsType<PlayerInteractCondition>(open.When);
        Assert.Equal("closing", open.To);

        Assert.Equal("base:door_close", door.States["closing"].Animation);
        var closing = Assert.Single(door.States["closing"].Transitions);
        Assert.Equal(new TimerCondition(20), closing.When);
        Assert.Equal("closed", closing.To);

        Assert.True(blocks.TryIdOf("base:door", out var id));
        Assert.Equal("base:door", blocks.Get(id).Behavior);
    }

    [Fact]
    public void RealMods_DoorOpenAnimationResolves()
    {
        var (_, _, _, _, animations) = Load();
        Assert.True(animations.TryGet("base:door_open", out var open));
        Assert.Equal(1.0f, open.Duration);
        Assert.False(open.Loop);
        Assert.Equal(2, open.Keyframes.Count);
        Assert.Equal(0f, open.Keyframes[0].Time);
        Assert.Equal(0f, open.Keyframes[0].Rotation.Y);
        Assert.Equal(1.0f, open.Keyframes[1].Time);
        Assert.Equal(-90f, open.Keyframes[1].Rotation.Y);
        Assert.True(animations.TryGet("base:door_close", out _));
    }

    [Fact]
    public void RealMods_ProvideStoneGrassAndItems()
    {
        var (_, blocks, items, _, _) = Load();
        Assert.True(blocks.TryIdOf("base:stone", out var stone));
        Assert.True(blocks.TryIdOf("base:grass", out _));
        Assert.True(blocks.TryIdOf("base:door", out var door));
        Assert.True(items.TryIdOf("base:stone_item", out var si));
        Assert.Equal(stone, items.Get(si).PlacesBlock);
        Assert.True(items.TryIdOf("base:door_item", out var di));
        Assert.Equal(door, items.Get(di).PlacesBlock);
    }

    [Fact]
    public void RealMods_ConnectedBlocksLoad()
    {
        var (report, blocks, items, _, _) = Load();
        Assert.Empty(report.Warnings);

        var fence = blocks.Get(blocks.IdOf("base:fence")).Shape!;
        Assert.Equal("fence", fence.Group);
        Assert.Equal(8, fence.Arms.Count); // 横木 2 本 × 4 方向

        var pane = blocks.Get(blocks.IdOf("base:glass_pane")).Shape!;
        Assert.Equal("pane", pane.Group);
        Assert.Equal(4, pane.Arms.Count);
        Assert.Equal(new Box(new Vec3(0.4375f, 0, 0.4375f), new Vec3(0.5625f, 1, 0.5625f)), pane.Center);

        var stairs = blocks.Get(blocks.IdOf("base:stairs")).Shape!;
        Assert.True(stairs.HasFacing);
        Assert.Equal(3, stairs.Arms.Count);
        Assert.Null(stairs.Arms[0].When);

        foreach (var name in new[] { "fence", "glass_pane", "stairs" })
        {
            Assert.True(items.TryIdOf("base:" + name + "_item", out var iid));
            Assert.Equal(blocks.IdOf("base:" + name), items.Get(iid).PlacesBlock);
        }
    }

    [Fact]
    public void RealMods_LadderIsThinFullHeightPanelWithItem()
    {
        var (report, blocks, items, _, _) = Load();
        Assert.Empty(report.Warnings);

        Assert.True(blocks.TryIdOf("base:ladder", out var id), "base:ladder が登録されていません");
        var shape = blocks.Get(id).Shape!;
        Assert.Equal("ladder", shape.Group);

        // 壁に付く薄い板: 水平の一方の軸の厚みが 0.125 以下で、高さは 0〜1。
        var panel = shape.Center;
        var thickness = Math.Min(panel.Max.X - panel.Min.X, panel.Max.Z - panel.Min.Z);
        Assert.True(thickness <= 0.125f, $"はしごの厚みが {thickness} です（0.125 以下のはず）");
        Assert.Equal(0f, panel.Min.Y);
        Assert.Equal(1f, panel.Max.Y);
        Assert.Empty(shape.Arms);

        Assert.True(items.TryIdOf("base:ladder_item", out var iid));
        Assert.Equal(id, items.Get(iid).PlacesBlock);
    }

    [Fact]
    public void RealMods_WaterIsLiquidAndNotOpaque()
    {
        var (report, blocks, _, _, _) = Load();
        Assert.Empty(report.Warnings);

        Assert.True(blocks.TryIdOf("base:water", out var id));
        var water = blocks.Get(id);
        Assert.True(water.Liquid);
        Assert.False(water.IsOpaque);
        Assert.Equal(new Color32(132, 204, 196), water.Color);
    }

    [Fact]
    public void RealMods_Sandstone_IsRegisteredAsOpaqueCubeWithColor()
    {
        var (report, blocks, _, _, _) = Load();
        Assert.Empty(report.Warnings);

        Assert.True(blocks.TryIdOf("base:sandstone", out var id));
        var sandstone = blocks.Get(id);
        Assert.True(sandstone.IsOpaque);
        Assert.Equal(new Color32(196, 178, 124), sandstone.Color);
    }

    /// <summary>Load() と同じ読み込みを行い、ArtTexturePaths を見るために loader も返す。</summary>
    private static (LoadReport report, BlockRegistry blocks, ModLoader loader) LoadWithLoader()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var behaviors = new BehaviorRegistry();
        var animations = new AnimationRegistry();
        var loader = new ModLoader(blocks, items, report, behaviors, animations);
        loader.LoadMods(RealModsRoot());
        return (report, blocks, loader);
    }

    [Fact]
    public void RealMods_GrassHasPerFaceArt()
    {
        var (report, blocks, _) = LoadWithLoader();
        Assert.Empty(report.Warnings);

        var grass = blocks.Get(blocks.IdOf("base:grass"));
        Assert.NotNull(grass.Faces);
        Assert.Equal("art:grass_top", grass.Faces!.Top);
        Assert.Equal("art:grass_side", grass.Faces.Side);
        Assert.Equal("art:dirt", grass.Faces.Bottom);
        Assert.Null(grass.Texture);
        Assert.Equal(new Color32(40, 110, 40), grass.Color);
    }

    [Fact]
    public void RealMods_GrassArtNamesAreRegisteredInOrder()
    {
        var (_, blocks, _) = LoadWithLoader();
        // base で絵を使うブロックは土・草・石。登録は mod ファイルの読み込み順（ファイル名順: dirt.json、grass.json、stone.json）になり、
        // 草の 3 面は上・側・下の順で続く。
        Assert.Equal(new[] { "dirt", "grass_top", "grass_side", "stone" }, blocks.ArtTextureNames);
    }

    [Fact]
    public void RealMods_GrassArtPathsPointToCommittedPngs()
    {
        var (_, _, loader) = LoadWithLoader();
        foreach (var name in new[] { "grass_top", "grass_side", "dirt" })
        {
            Assert.True(loader.ArtTexturePaths.TryGetValue(name, out var path), $"絵の名前が登録されていません: {name}");
            Assert.True(File.Exists(path), $"PNG がありません: {path}");
        }
    }

    [Fact]
    public void RealMods_ArtUsesLeaveRoomForEditor()
    {
        var (_, blocks, _) = LoadWithLoader();
        // 基本の絵は 4 つ（土・草の上と横・石）。残りの 7 升をエディタの絵に残す（石の絵で 1 升使うため、旧い 8 升から 7 へ）。
        Assert.True(blocks.ArtTextureNames.Count <= TextureAtlasLayout.ArtCapacity - 7);
    }

    [Fact]
    public void RealMods_RedSand_IsRegisteredWithSandBehaviorAndRedColor()
    {
        var (report, blocks, _) = LoadWithLoader();
        Assert.True(blocks.TryIdOf("base:red_sand", out var id), "base:red_sand が登録されていません");

        var red = blocks.Get(id);
        var sand = blocks.Get(blocks.IdOf("base:sand"));
        Assert.True(red.IsOpaque);
        Assert.Equal(new Color32(222, 160, 110), red.Color);
        Assert.Equal("grain", red.Texture);
        // 振る舞いは砂と同じ。砂には落下の定義がまだ無い（behavior も null）ので、同じ値であることだけを確かめる。
        Assert.Equal(sand.Behavior, red.Behavior);
        Assert.Equal(sand.Shape, red.Shape);
        Assert.Equal(sand.Movable, red.Movable);
        Assert.Equal(sand.Liquid, red.Liquid);
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void RealMods_Slab_IsHalfHeightLikeStairsStep()
    {
        var (report, blocks, _) = LoadWithLoader();
        Assert.Empty(report.Warnings);
        Assert.True(blocks.TryIdOf("base:slab", out var id), "base:slab が登録されていません");

        // 高さは 0 から 0.5 まで。階段の段差（center の max.y = 0.5）と同じ高さであることを確かめる。
        var slab = blocks.Get(id).Shape;
        Assert.NotNull(slab);
        var stairs = blocks.Get(blocks.IdOf("base:stairs")).Shape!;
        Assert.Equal(0f, slab!.Center.Min.Y);
        Assert.Equal(0.5f, slab.Center.Max.Y);
        Assert.Equal(stairs.Center.Max.Y, slab.Center.Max.Y);
    }
}
