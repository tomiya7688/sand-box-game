using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>構造物テストの共通の土台。</summary>
internal static class StructureTestKit
{
    /// <summary>リポジトリ直下の実 mods/ を読んだレジストリ。</summary>
    public static (BlockRegistry Blocks, BehaviorRegistry Behaviors, string ModsRoot) LoadRealMods()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var root = Path.Combine(dir!.FullName, "mods");

        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var behaviors = new BehaviorRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(root);
        return (blocks, behaviors, root);
    }

    /// <summary>リポジトリ直下のフォルダ（project.godot のある所）。</summary>
    public static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    /// <summary>実 mods/ を読み、構造物のライブラリと読み込みの報告も返す。</summary>
    public static (BlockRegistry Blocks, BehaviorRegistry Behaviors, StructureLibrary Structures, LoadReport Report) LoadRealModsWithStructures()
    {
        var root = Path.Combine(RepoRoot(), "mods");
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var behaviors = new BehaviorRegistry();
        var structures = new StructureLibrary();
        new ModLoader(blocks, new ItemRegistry(), report, behaviors, new AnimationRegistry(), structures).LoadMods(root);
        return (blocks, behaviors, structures, report);
    }

    /// <summary>指定のチャンクだけを空気で足した World（動きの束縛つき）。MeshDirty と SaveDirty は全て false にして返す。</summary>
    public static (World World, ActiveBehaviorSet Active) NewWorld(BlockRegistry blocks, BehaviorRegistry behaviors, params (int cx, int cz)[] chunks)
    {
        var world = new World(blocks);
        var active = new ActiveBehaviorSet();
        var byBlock = new Dictionary<ushort, BehaviorDefinition>();
        for (var id = 0; id < blocks.Count; id++)
        {
            var def = blocks.Get((ushort)id);
            if (def.Behavior is { } bh && behaviors.TryGet(bh, out var bd)) byBlock[(ushort)id] = bd;
        }
        world.BindBehaviors(byBlock, active);
        foreach (var (cx, cz) in chunks) world.AddChunk(new Chunk(new ChunkPos(cx, cz)));
        foreach (var c in world.LoadedChunks) { c.MeshDirty = false; c.SaveDirty = false; }
        return (world, active);
    }

    /// <summary>短くテンプレートを作る補助。</summary>
    public static StructureTemplate Box(int sx, int sy, int sz, params StructureCell[] cells)
    {
        Assert.True(StructureTemplate.TryCreate("t", new StructureSize(sx, sy, sz), cells, null, out var t, out var error), error);
        return t!;
    }

    /// <summary>Path.GetTempPath() の下の一意なフォルダ。</summary>
    public static string NewTempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "structure-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }
}
