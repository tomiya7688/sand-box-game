using SandBox.Core;
using Xunit;

namespace Core.Tests;

// has / take / give が指すアイテムの読み込み時の解決（#308）。ID はこのテスト専用の架空のもの。
public class InventoryReferenceTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "invref_" + Guid.NewGuid().ToString("N"));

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

    private (LoadReport Report, BehaviorDefinition Def) Load(string when, string onEnter)
    {
        Write("m", "behaviors", "d.json",
            "{\"id\":\"m:d\",\"initial\":\"a\",\"states\":{"
            + "\"a\":{\"transitions\":[{\"when\":" + when + ",\"to\":\"b\"}]},"
            + "\"b\":{\"on_enter\":[" + onEnter + "],\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"a\"}]}}}");
        // アイテムは行動定義より後の mod にあっても解決できる
        Write("z", "items", "log.json", "{\"id\":\"z:log\"}");
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(_tmp);
        return (report, behaviors.Get("m:d"));
    }

    private const string Click = "{\"player_interact\":true}";

    [Fact]
    public void InventoryEffect_KnownItems_NoWarning()
    {
        var (report, def) = Load("{\"all\":[" + Click + ",{\"has\":{\"item\":\"z:log\",\"count\":1}}]}",
            "{\"take\":{\"item\":\"z:log\",\"count\":1}}");
        Assert.Empty(report.Warnings);
        Assert.IsType<AllCondition>(def.States["a"].Transitions[0].When);
    }

    [Fact]
    public void InventoryCondition_UnknownItem_DisablesTransition()
    {
        var (report, def) = Load("{\"not\":{\"has\":{\"item\":\"z:nope\",\"count\":1}}}", "");
        Assert.Single(report.Warnings, w => w.Contains("z:nope"));
        Assert.Equal(new NeverCondition(), def.States["a"].Transitions[0].When);
    }

    [Theory]
    [InlineData("take")]
    [InlineData("give")]
    public void InventoryEffect_UnknownItem_DisablesTransition(string key)
    {
        var (report, def) = Load(Click, "{\"" + key + "\":{\"item\":\"z:nope\",\"count\":1}}");
        Assert.Single(report.Warnings, w => w.Contains("z:nope"));
        Assert.Equal(new NeverCondition(), def.States["a"].Transitions[0].When);
    }

    [Fact]
    public void InventoryCondition_UnknownItemInAny_OnlyThatBranchIsFalse()
    {
        // any の中の未知アイテムの has は、その枝だけ偽。もう一方の枝（右クリック）は有効なまま残る。
        var (report, def) = Load("{\"any\":[{\"has\":{\"item\":\"z:nope\",\"count\":1}}," + Click + "]}", "");
        Assert.Single(report.Warnings, w => w.Contains("z:nope"));
        var any = Assert.IsType<AnyCondition>(def.States["a"].Transitions[0].When);
        Assert.Equal(2, any.Items.Count);
        Assert.IsType<NeverCondition>(any.Items[0]);
        Assert.IsType<PlayerInteractCondition>(any.Items[1]);
    }

    [Fact]
    public void InventoryCondition_UnknownItemUnderNotInAny_OnlyThatBranchIsFalse()
    {
        // any の枝が not の中の未知アイテムの has なら、その枝ごと偽（not(偽) を真にして枝を常に生かさない）。もう一方の枝は有効なまま残る。
        var (report, def) = Load("{\"any\":[{\"not\":{\"has\":{\"item\":\"z:nope\",\"count\":1}}}," + Click + "]}", "");
        Assert.Single(report.Warnings, w => w.Contains("z:nope"));
        var any = Assert.IsType<AnyCondition>(def.States["a"].Transitions[0].When);
        Assert.Equal(2, any.Items.Count);
        Assert.IsType<NeverCondition>(any.Items[0]);
        Assert.IsType<PlayerInteractCondition>(any.Items[1]);
    }

    [Fact]
    public void InventoryEffect_NonClickTransition_Warns()
    {
        var (report, _) = Load("{\"timer\":1}", "{\"give\":{\"item\":\"z:log\",\"count\":1}}");
        Assert.Single(report.Warnings, w => w.Contains("右クリックのあったティック"));
    }
}
