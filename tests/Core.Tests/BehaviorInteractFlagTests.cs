using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 行動定義の "interact": true は、右クリックを Interact（操作）にする宣言。無ければ右クリックは設置のまま（#477）。
public class BehaviorInteractFlagTests
{
    private const string Minimal = "{\"id\":\"t:x\",\"initial\":\"a\",\"states\":{\"a\":{\"transitions\":[]}}}";

    [Fact]
    public void InteractTrue_ParsesAsTrue()
    {
        var json = "{\"id\":\"t:x\",\"initial\":\"a\",\"interact\":true,\"states\":{\"a\":{\"transitions\":[]}}}";
        var def = BehaviorJson.Parse(json, out var error);
        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.True(def!.Interact);
    }

    [Fact]
    public void InteractAbsent_ParsesAsFalse()
    {
        var def = BehaviorJson.Parse(Minimal, out var error);
        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.False(def!.Interact);
    }

    [Fact]
    public void InteractFalse_ParsesAsFalse()
    {
        var json = "{\"id\":\"t:x\",\"initial\":\"a\",\"interact\":false,\"states\":{\"a\":{\"transitions\":[]}}}";
        var def = BehaviorJson.Parse(json, out _);
        Assert.NotNull(def);
        Assert.False(def!.Interact);
    }

    [Fact]
    public void InteractNotBoolean_IsRejected()
    {
        var json = "{\"id\":\"t:x\",\"initial\":\"a\",\"interact\":\"yes\",\"states\":{\"a\":{\"transitions\":[]}}}";
        var def = BehaviorJson.Parse(json, out var error);
        Assert.Null(def);
        Assert.Contains("interact", error);
    }

    [Fact]
    public void BaseWorkbench_DeclaresInteract()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var behaviors = new BehaviorRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(RealModsRoot());
        Assert.True(behaviors.TryGet("base:workbench", out var wb));
        Assert.True(wb!.Interact);
    }

    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }
}
