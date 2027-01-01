using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// #108: 操作できるブロックでも、動作の対象（有効集合）に無い位置では Interact が何もしない。
/// 呼び出し側が理由を出せるよう、対象かどうかを先に問い合わせられることを確かめる。
/// </summary>
public class BehaviorInteractTargetTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    [Fact]
    public void IsActiveAt_PositionOutsideActiveSet_IsFalse_AndInteractDoesNothing()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var behaviors = new BehaviorRegistry();
        new ModLoader(blocks, items, report, behaviors, new AnimationRegistry()).LoadMods(RealModsRoot());

        var dirtId = blocks.IdOf("base:dirt");
        var world = new World(blocks);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var pos = new WorldPos(0, 60, 0);
        world.SetBlock(pos, dirtId);
        var engine = new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition> { [dirtId] = behaviors.Get("base:dirt") }, new ActiveBehaviorSet(), seed: 0);

        // 操作はできる種類のブロックだが、動作の対象外の位置
        Assert.True(engine.AcceptsInteract(dirtId, items.IdOf("base:wheat_seed_item")));
        Assert.False(engine.IsActiveAt(pos));
        engine.Interact(pos, null);
        Assert.False(world.GetChunk(pos.Chunk)!.GetBehaviorState(pos.LocalX, pos.Y, pos.LocalZ)?.InteractPending ?? false);
    }

    [Fact]
    public void IsActiveAt_PositionInActiveSet_IsTrue()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var behaviors = new BehaviorRegistry();
        new ModLoader(blocks, items, report, behaviors, new AnimationRegistry()).LoadMods(RealModsRoot());

        var dirtId = blocks.IdOf("base:dirt");
        var active = new ActiveBehaviorSet();
        var pos = new WorldPos(0, 60, 0);
        active.Add(pos);
        var engine = new BehaviorEngine(new World(blocks), new Dictionary<ushort, BehaviorDefinition> { [dirtId] = behaviors.Get("base:dirt") }, active, seed: 0);

        Assert.True(engine.IsActiveAt(pos));
    }
}
