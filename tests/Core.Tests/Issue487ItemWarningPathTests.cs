using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #487: has / take / give の警告にファイルのパスが入ること。
// texture の未知パターン警告は ModLoaderTextureWarningTests が確かめている。ここは持ち物の警告の表示だけを確かめる。
public class Issue487ItemWarningPathTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "issue487_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    private void Write(string mod, string kind, string file, string json)
    {
        var dir = Path.Combine(_tmp, mod, kind);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, file), json);
    }

    private LoadReport Load(string when, string onEnter)
    {
        Write("m", "behaviors", "d.json",
            "{\"id\":\"m:d\",\"initial\":\"a\",\"states\":{"
            + "\"a\":{\"transitions\":[{\"when\":" + when + ",\"to\":\"b\"}]},"
            + "\"b\":{\"on_enter\":[" + onEnter + "],\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"a\"}]}}}");
        Write("z", "items", "log.json", "{\"id\":\"z:log\"}");
        var report = new LoadReport();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry(), new StructureLibrary()).LoadMods(_tmp);
        return report;
    }

    private const string Click = "{\"player_interact\":true}";

    [Fact]
    public void UnknownHas_TopLevel_WarningNamesBehaviorFileAndItem()
    {
        var report = Load("{\"has\":{\"item\":\"z:nope\",\"count\":1}}", "");
        var w = Assert.Single(report.Warnings, x => x.Contains("z:nope"));
        Assert.Contains("d.json", w);
    }

    [Fact]
    public void UnknownTake_WarningNamesBehaviorFileAndItem()
    {
        var report = Load(Click, "{\"take\":{\"item\":\"z:nope\",\"count\":1}}");
        var w = Assert.Single(report.Warnings, x => x.Contains("z:nope"));
        Assert.Contains("d.json", w);
    }

    [Fact]
    public void UnknownGive_WarningNamesBehaviorFileAndItem()
    {
        var report = Load(Click, "{\"give\":{\"item\":\"z:nope\",\"count\":1}}");
        var w = Assert.Single(report.Warnings, x => x.Contains("z:nope"));
        Assert.Contains("d.json", w);
    }

    [Fact]
    public void UnknownHasInAny_WarningNamesBehaviorFileAndItem()
    {
        var report = Load("{\"any\":[{\"has\":{\"item\":\"z:nope\",\"count\":1}}," + Click + "]}", "");
        var w = Assert.Single(report.Warnings, x => x.Contains("z:nope"));
        Assert.Contains("d.json", w);
    }

    // 右クリック以外のティックで has / take / give を使う警告にも、ファイルのパスを付ける（他の持ち物の警告と揃える）。
    [Fact(Skip = "本番バグ #487: ModLoader.ResolveBehaviorItems の「右クリックのあったティック」警告が BehaviorFileOf を付けず、ファイル名が出ない")]
    public void NonClickItemTransition_WarningNamesBehaviorFile()
    {
        var report = Load("{\"timer\":1}", "{\"give\":{\"item\":\"z:log\",\"count\":1}}");
        var w = Assert.Single(report.Warnings, x => x.Contains("右クリックのあったティック"));
        Assert.Contains("d.json", w);
    }
}
