using SandBox.Core;

namespace Core.Tests;

public class AnimationDefinitionTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "anim_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    private void Write(string kind, string file, string json)
    {
        var dir = Path.Combine(_tmp, "t", kind);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, file), json);
    }

    private (LoadReport report, AnimationRegistry anims, BehaviorRegistry behaviors) Load(string root)
    {
        var report = new LoadReport();
        var anims = new AnimationRegistry();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors, anims).LoadMods(root);
        return (report, anims, behaviors);
    }

    [Fact]
    public void DoorOpen_Loads()
    {
        var (report, anims, _) = Load(TestPaths.ModsRoot);
        Assert.True(anims.TryGet("base:door_open", out var a));
        Assert.Equal(1.0f, a.Duration);
        Assert.False(a.Loop);
        Assert.Equal(2, a.Keyframes.Count);
        Assert.Equal(0f, a.Keyframes[0].Time);
        Assert.Equal(new Vec3(0, 0, 0), a.Keyframes[0].Position);
        Assert.Equal(new Vec3(1, 1, 1), a.Keyframes[0].Scale);
        Assert.Equal(new Vec3(0, 0, 0), a.Keyframes[0].Rotation);
        Assert.Equal(1.0f, a.Keyframes[1].Time);
        Assert.Equal(new Vec3(0, 90, 0), a.Keyframes[1].Rotation);
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void PositionAndScale_AreRead()
    {
        Write("animations", "a.json", """
        {"id":"t:a","duration":2,"loop":true,"keyframes":[
          {"time":0,"position":[1,2,3],"scale":[2,2,2]},
          {"time":1,"position":[4,5,6]},
          {"time":2,"position":[1,2,3],"scale":[2,2,2]}]}
        """);
        var (report, anims, _) = Load(_tmp);
        Assert.True(anims.TryGet("t:a", out var a));
        Assert.True(a.Loop);
        Assert.Equal(new Vec3(1, 2, 3), a.Keyframes[0].Position);
        Assert.Equal(new Vec3(2, 2, 2), a.Keyframes[0].Scale);
        Assert.Equal(new Vec3(4, 5, 6), a.Keyframes[1].Position);
        Assert.Equal(new Vec3(1, 1, 1), a.Keyframes[1].Scale);
        Assert.Empty(report.Warnings);
    }

    [Theory]
    [InlineData("""{"id":"t:a","duration":1,"keyframes":[{"time":0.5},{"time":1}]}""")] // 先頭が 0 でない
    [InlineData("""{"id":"t:a","duration":1,"keyframes":[{"time":0},{"time":0.5}]}""")] // 末尾が duration でない
    [InlineData("""{"id":"t:a","duration":1,"keyframes":[{"time":0},{"time":0.8},{"time":0.4},{"time":1}]}""")] // 昇順でない
    [InlineData("""{"id":"t:a","duration":1,"keyframes":[{"time":0},{"time":0.5},{"time":0.5},{"time":1}]}""")] // 重複 time
    [InlineData("""{"id":"t:a","duration":1,"keyframes":[]}""")]
    [InlineData("""{"id":"t:a","duration":0,"keyframes":[{"time":0}]}""")]
    [InlineData("""{"id":"t:a","duration":1,"keyframes":[{"time":0,"rotation":[0,0]},{"time":1}]}""")]
    [InlineData("""{"id":"t:a","duration":1,"keyframes":[{"time":0,"scale":"x"},{"time":1}]}""")]
    [InlineData("""{"id":"t:a","keyframes":[{"time":0},{"time":1}]}""")] // duration 無し
    [InlineData("""{"id":"bad id","duration":1,"keyframes":[{"time":0},{"time":1}]}""")]
    [InlineData("""{ not json""")]
    public void Invalid_IsDroppedWithWarning(string json)
    {
        Write("animations", "bad.json", json);
        var (report, anims, _) = Load(_tmp);
        Assert.Equal(0, anims.Count);
        Assert.Single(report.Warnings);
        Assert.Contains("bad.json", report.Warnings[0]);
    }

    [Fact]
    public void Tolerance_AcceptsSmallDrift()
    {
        Write("animations", "a.json", """{"id":"t:a","duration":1,"keyframes":[{"time":0.00005},{"time":1.00005}]}""");
        var (report, anims, _) = Load(_tmp);
        Assert.True(anims.TryGet("t:a", out _));
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void Tolerance_RejectsLargerDrift()
    {
        Write("animations", "a.json", """{"id":"t:a","duration":1,"keyframes":[{"time":0},{"time":1.001}]}""");
        var (report, anims, _) = Load(_tmp);
        Assert.Equal(0, anims.Count);
        Assert.Single(report.Warnings);
    }

    [Fact]
    public void DuplicateId_KeepsFirstAndWarns()
    {
        Write("animations", "a.json", """{"id":"t:a","duration":1,"keyframes":[{"time":0},{"time":1}]}""");
        Write("animations", "b.json", """{"id":"t:a","duration":5,"keyframes":[{"time":0},{"time":5}]}""");
        var (report, anims, _) = Load(_tmp);
        Assert.True(anims.TryGet("t:a", out var a));
        Assert.Equal(1f, a.Duration);
        Assert.Single(report.Warnings);
        Assert.Contains("b.json", report.Warnings[0]);
    }

    [Fact]
    public void BehaviorState_WithMissingAnimation_IsNulledWithWarning()
    {
        Write("behaviors", "b.json", """
        {"id":"t:b","initial":"s","states":{
          "s":{"animation":"t:missing","transitions":[{"when":{"timer":5},"to":"u"}]},
          "u":{"animation":"t:a","transitions":[]}}}
        """);
        Write("animations", "a.json", """{"id":"t:a","duration":1,"keyframes":[{"time":0},{"time":1}]}""");
        var (report, _, behaviors) = Load(_tmp);
        var b = behaviors.Get("t:b");
        Assert.Null(b.States["s"].Animation);
        Assert.Equal("t:a", b.States["u"].Animation);
        Assert.Equal("u", b.States["s"].Transitions[0].To);
        Assert.Single(report.Warnings);
        Assert.Contains("t:missing", report.Warnings[0]);
    }

    [Fact]
    public void BehaviorAnimation_ResolvesAcrossMods_RegardlessOfOrder()
    {
        // behaviors は mod "a"、animations は後ろの mod "z" にある
        var d1 = Path.Combine(_tmp, "a", "behaviors");
        var d2 = Path.Combine(_tmp, "z", "animations");
        Directory.CreateDirectory(d1);
        Directory.CreateDirectory(d2);
        File.WriteAllText(Path.Combine(d1, "b.json"),
            """{"id":"a:b","initial":"s","states":{"s":{"animation":"z:an","transitions":[]}}}""");
        File.WriteAllText(Path.Combine(d2, "an.json"),
            """{"id":"z:an","duration":1,"keyframes":[{"time":0},{"time":1}]}""");
        var (report, _, behaviors) = Load(_tmp);
        Assert.Equal("z:an", behaviors.Get("a:b").States["s"].Animation);
        Assert.Empty(report.Warnings);
    }
}
