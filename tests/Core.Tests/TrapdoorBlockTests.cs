using SandBox.Core;

namespace Core.Tests;

/// <summary>base:trapdoor（跳ね上げ戸）が実 mods/ から読み込まれ、薄い板の形とレバー信号による開閉の行動を持つことを確かめる。</summary>
public class TrapdoorBlockTests
{
    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static (LoadReport report, BlockRegistry blocks, BehaviorRegistry behaviors, AnimationRegistry animations) LoadAll()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var behaviors = new BehaviorRegistry();
        var animations = new AnimationRegistry();
        new ModLoader(blocks, items, report, behaviors, animations).LoadMods(RealModsRoot());
        return (report, blocks, behaviors, animations);
    }

    private static (LoadReport report, BlockRegistry blocks, BehaviorRegistry behaviors) Load()
    {
        var (report, blocks, behaviors, _) = LoadAll();
        return (report, blocks, behaviors);
    }

    [Fact]
    public void Trapdoor_LoadsWithoutWarnings()
    {
        var (report, blocks, _) = Load();
        Assert.Empty(report.Warnings);
        Assert.True(blocks.TryIdOf("base:trapdoor", out _));
    }

    [Fact]
    public void Trapdoor_IsThinFlatPlateWithFacing()
    {
        var (_, blocks, _) = Load();
        var def = blocks.Get(blocks.IdOf("base:trapdoor"));
        Assert.NotNull(def.Shape);
        Assert.True(def.Shape!.HasFacing);
        Assert.Equal("trapdoor", def.Shape.Group);
        Assert.Equal(new Box(new Vec3(0, 0, 0), new Vec3(1, 0.25f, 1)), def.Shape.Center);
        Assert.Empty(def.Shape.Arms);
        Assert.False(def.IsOpaque);
        Assert.Equal("base:trapdoor", def.Behavior);
    }

    [Fact]
    public void Trapdoor_OpensOnSignalAndClosesWithoutIt()
    {
        var (_, _, behaviors) = Load();
        Assert.True(behaviors.TryGet("base:trapdoor", out var trapdoor));
        Assert.Equal("closed", trapdoor.Initial);
        Assert.Equal(new[] { "closed", "closing", "open", "opening" }, trapdoor.States.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());

        var closed = Assert.Single(trapdoor.States["closed"].Transitions);
        Assert.Equal(new SignalAtLeastCondition(1), closed.When);
        Assert.Equal("opening", closed.To);

        var opening = Assert.Single(trapdoor.States["opening"].Transitions);
        Assert.Equal(new TimerCondition(5), opening.When);
        Assert.Equal("open", opening.To);

        var open = Assert.Single(trapdoor.States["open"].Transitions);
        Assert.Equal(new NotCondition(new SignalAtLeastCondition(1)), open.When);
        Assert.Equal("closing", open.To);

        var closing = Assert.Single(trapdoor.States["closing"].Transitions);
        Assert.Equal(new TimerCondition(5), closing.When);
        Assert.Equal("closed", closing.To);
    }

    [Fact]
    public void Trapdoor_OpenAndClose_HaveAnimations()
    {
        var (_, _, behaviors, animations) = LoadAll();
        Assert.True(behaviors.TryGet("base:trapdoor", out var trapdoor));

        // 開く途中・開いたまま・閉じる途中のどの状態にも、対応する開閉アニメが付いている
        Assert.Equal("base:trapdoor_open", trapdoor.States["opening"].Animation);
        Assert.Equal("base:trapdoor_held", trapdoor.States["open"].Animation);
        Assert.Equal("base:trapdoor_close", trapdoor.States["closing"].Animation);
        Assert.Null(trapdoor.States["closed"].Animation);

        // 閉じる動きが最後に closed へ戻る（アニメの後に板が閉じた状態へ戻る）
        Assert.Contains(trapdoor.States["closing"].Transitions, t => t.To == "closed");

        // 参照しているアニメが実際に読み込まれている
        Assert.True(animations.TryGet("base:trapdoor_open", out _));
        Assert.True(animations.TryGet("base:trapdoor_held", out _));
        Assert.True(animations.TryGet("base:trapdoor_close", out _));
    }

    [Fact]
    public void Trapdoor_OpenState_HoldsPlateAtMinus90AroundHinge()
    {
        var (_, blocks, behaviors, animations) = LoadAll();
        Assert.True(behaviors.TryGet("base:trapdoor", out var trapdoor));

        // open 状態の形は定義の中心の薄い板のまま（状態では形は変えず、アニメで回す）
        var def = blocks.Get(blocks.IdOf("base:trapdoor"));
        Assert.Equal(new Box(new Vec3(0, 0, 0), new Vec3(1, 0.25f, 1)), def.Shape!.Center);

        // open 状態のアニメ（held）は、ヒンジ（pivot）を軸に -90 度回した姿勢で止まる
        Assert.True(animations.TryGet(trapdoor.States["open"].Animation!, out var held));
        var pose = KeyframeSampler.Sample(held, 0f);
        Assert.Equal(new Vec3(0.5f, 0.125f, 0.125f), pose.Pivot);
        Assert.Equal(new Vec3(-90, 0, 0), pose.Rotation);
        Assert.Equal(new Vec3(0, 0, 0), pose.Position);
        Assert.Equal(new Vec3(1, 1, 1), pose.Scale);
        Assert.Equal(0f, pose.YawDegrees);
    }
}
