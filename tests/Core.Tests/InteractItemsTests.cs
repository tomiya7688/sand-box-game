using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 行動定義の "interact_items"（持ち物で操作を限る一般的な仕組み）を確かめる。
/// 実 mods/base の土（base:dirt）は、種を持っているときだけ右クリックが操作（耕す）になり、石を持っているときは設置になる。
/// </summary>
public class InteractItemsTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static BehaviorDefinition Synthetic(bool interact) =>
        new BehaviorDefinition("test:block", "idle", new Dictionary<string, StateDefinition>
        {
            ["idle"] = new StateDefinition(null, null, Array.Empty<Transition>()),
        }) { Interact = interact };

    [Fact]
    public void RealDirt_HoldingStone_PlacesBlock()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var behaviors = new BehaviorRegistry();
        new ModLoader(blocks, items, report, behaviors, new AnimationRegistry()).LoadMods(RealModsRoot());

        var dirtId = blocks.IdOf("base:dirt");
        var engine = new BehaviorEngine(new World(blocks), new Dictionary<ushort, BehaviorDefinition> { [dirtId] = behaviors.Get("base:dirt") }, new ActiveBehaviorSet(), seed: 0);
        var stone = items.IdOf("base:stone_item");

        Assert.Equal(RightClickAction.Place, RightClickRule.Decide(true, engine.AcceptsInteract(dirtId, stone)));
    }

    [Fact]
    public void RealDirt_HoldingSeed_Interacts()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var behaviors = new BehaviorRegistry();
        new ModLoader(blocks, items, report, behaviors, new AnimationRegistry()).LoadMods(RealModsRoot());

        var dirtId = blocks.IdOf("base:dirt");
        var engine = new BehaviorEngine(new World(blocks), new Dictionary<ushort, BehaviorDefinition> { [dirtId] = behaviors.Get("base:dirt") }, new ActiveBehaviorSet(), seed: 0);
        var seed = items.IdOf("base:wheat_seed_item");

        Assert.Equal(RightClickAction.Interact, RightClickRule.Decide(true, engine.AcceptsInteract(dirtId, seed)));
    }

    [Fact]
    public void InteractWithoutItemList_StillInteractsWithNothingHeld()
    {
        // interact_items を書かない既存の定義は、従来どおり持ち物に関係なく操作になる
        const ushort block = 7;
        var engine = new BehaviorEngine(new World(new BlockRegistry()), new Dictionary<ushort, BehaviorDefinition> { [block] = Synthetic(interact: true) }, new ActiveBehaviorSet(), seed: 0);

        Assert.True(engine.AcceptsInteract(block));
        Assert.True(engine.AcceptsInteract(block, null));
        Assert.True(engine.AcceptsInteract(block, 3));
    }

    [Fact]
    public void InteractItemList_NothingHeld_DoesNotInteract()
    {
        var listed = new ItemListDefinition(new[] { "test:seed_item" }, new ushort[] { 9 });
        const ushort block = 7;
        var engine = new BehaviorEngine(new World(new BlockRegistry()), new Dictionary<ushort, BehaviorDefinition> { [block] = listed.Definition }, new ActiveBehaviorSet(), seed: 0);

        Assert.False(engine.AcceptsInteract(block, null));
        Assert.True(engine.AcceptsInteract(block, 9));
        Assert.False(engine.AcceptsInteract(block, 4));
    }

    private sealed record ItemListDefinition(IReadOnlyList<string> Names, IReadOnlyCollection<ushort> Ids)
    {
        public BehaviorDefinition Definition =>
            new BehaviorDefinition("test:block", "idle", new Dictionary<string, StateDefinition>
            {
                ["idle"] = new StateDefinition(null, null, Array.Empty<Transition>()),
            }) { Interact = true, InteractItemNames = Names, InteractItemIds = Ids.ToHashSet() };
    }
}
