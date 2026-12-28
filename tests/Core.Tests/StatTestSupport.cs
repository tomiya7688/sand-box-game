using SandBox.Core;

namespace Core.Tests;

/// <summary>実の mods/base を読み、数値（stat）の定義を返す。テストで PlayerState に渡す。</summary>
internal static class StatTestSupport
{
    private static readonly Lazy<StatRegistry> BaseStats = new(() =>
    {
        var loader = new ModLoader(new BlockRegistry(), new ItemRegistry(), new LoadReport(), new BehaviorRegistry(), new AnimationRegistry());
        loader.LoadMods(RealModsRoot());
        return loader.Stats;
    });

    /// <summary>mods/base/stats から読んだ定義（health と hunger）。</summary>
    public static StatRegistry Base => BaseStats.Value;

    /// <summary>旧の health / hunger 引数を、保存された数値の辞書にする（どちらも無ければ null）。</summary>
    public static Dictionary<string, int>? Saved(int? health = null, int? hunger = null)
    {
        if (health is null && hunger is null) return null;
        var d = new Dictionary<string, int>(StringComparer.Ordinal);
        if (health is { } h) d["health"] = h;
        if (hunger is { } g) d["hunger"] = g;
        return d;
    }

    public static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }
}
