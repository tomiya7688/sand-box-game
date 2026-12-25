using SandBox.Core;

namespace Core.Tests;

public class AnimationEaseJsonTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "anim_ease_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    private void Write(string json)
    {
        var dir = Path.Combine(_tmp, "m", "animations");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "x.json"), json);
    }

    private (LoadReport report, AnimationRegistry anims) Load()
    {
        var report = new LoadReport();
        var anims = new AnimationRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, new BehaviorRegistry(), anims).LoadMods(_tmp);
        return (report, anims);
    }

    [Fact]
    public void Ease_ParsesAllNames()
    {
        Write("""
        {"id":"t:a","duration":4,"keyframes":[
          {"time":0,"ease":"in"},
          {"time":1,"ease":"out"},
          {"time":2,"ease":"in_out"},
          {"time":3,"ease":"linear"},
          {"time":4}]}
        """);
        var (report, anims) = Load();
        Assert.True(anims.TryGet("t:a", out var a));
        Assert.Equal(Ease.In, a.Keyframes[0].Ease);
        Assert.Equal(Ease.Out, a.Keyframes[1].Ease);
        Assert.Equal(Ease.InOut, a.Keyframes[2].Ease);
        Assert.Equal(Ease.Linear, a.Keyframes[3].Ease);
        Assert.Equal(Ease.Linear, a.Keyframes[4].Ease);
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void LastKeyframeEase_IsAcceptedWithoutWarning()
    {
        Write("""{"id":"t:a","duration":1,"keyframes":[{"time":0},{"time":1,"ease":"out"}]}""");
        var (report, anims) = Load();
        Assert.True(anims.TryGet("t:a", out var a));
        Assert.Equal(Ease.Out, a.Keyframes[^1].Ease);
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void Pivot_ParsesAndDefaults()
    {
        Write("""{"id":"t:a","duration":1,"pivot":[0,0.5,1],"keyframes":[{"time":0},{"time":1}]}""");
        var (report, anims) = Load();
        Assert.True(anims.TryGet("t:a", out var a));
        Assert.Equal(new Vec3(0, 0.5f, 1), a.Pivot);
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void Pivot_MissingIsDefault()
    {
        Write("""{"id":"t:a","duration":1,"keyframes":[{"time":0},{"time":1}]}""");
        var (report, anims) = Load();
        Assert.True(anims.TryGet("t:a", out var a));
        Assert.Equal(new Vec3(0.5f, 0.5f, 0.5f), a.Pivot);
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void Pivot_NullIsDefault()
    {
        Write("""{"id":"t:a","duration":1,"pivot":null,"keyframes":[{"time":0},{"time":1}]}""");
        var (report, anims) = Load();
        Assert.True(anims.TryGet("t:a", out var a));
        Assert.Equal(new Vec3(0.5f, 0.5f, 0.5f), a.Pivot);
        Assert.Single(report.Warnings); // Issue #60: null は警告 1 件
    }

    [Theory]
    [InlineData("""{"id":"t:a","duration":1,"keyframes":[{"time":0,"ease":"bounce"},{"time":1}]}""", "keyframes[0].ease")]
    [InlineData("""{"id":"t:a","duration":1,"keyframes":[{"time":0,"ease":1},{"time":1}]}""", "keyframes[0].ease")]
    [InlineData("""{"id":"t:a","duration":1,"pivot":[0,0.5],"keyframes":[{"time":0},{"time":1}]}""", "pivot")]
    [InlineData("""{"id":"t:a","duration":1,"pivot":[0,0.5,1.5],"keyframes":[{"time":0},{"time":1}]}""", "pivot[2]")]
    [InlineData("""{"id":"t:a","duration":1,"pivot":[0,-0.1,0],"keyframes":[{"time":0},{"time":1}]}""", "pivot[1]")]
    [InlineData("""{"id":"t:a","duration":1,"pivot":["a",0,0],"keyframes":[{"time":0},{"time":1}]}""", "pivot[0]")]
    [InlineData("""{"id":"t:a","duration":1,"pivot":0.5,"keyframes":[{"time":0},{"time":1}]}""", "pivot")]
    public void InvalidEaseOrPivot_DropsDefinitionWithPath(string json, string expectedPath)
    {
        Write(json);
        var (report, anims) = Load();
        Assert.Equal(0, anims.Count);
        var warning = Assert.Single(report.Warnings);
        Assert.Contains(expectedPath, warning);
    }
}
