using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 行動定義・形・ブロック ID 重複の読み込み時の警告（Issue #116 / #149 / #104 / #105 / #130 / #141）。
// 読み込み時に分かる誤りは警告にし、読み込みは止めない。
public class BehaviorLoadWarningTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "behwarn_" + Guid.NewGuid().ToString("N"));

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

    private (LoadReport report, BlockRegistry blocks, BehaviorRegistry behaviors) Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var behaviors = new BehaviorRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, behaviors, new AnimationRegistry()).LoadMods(_tmp);
        return (report, blocks, behaviors);
    }

    // 効果も信号も animation も無い行動定義
    private const string EmptyBehavior =
        "{\"id\":\"m:empty\",\"initial\":\"a\",\"states\":{\"a\":{\"transitions\":[]}}}";

    private void WriteBlock(string mod, string name, string? behavior = null, string? extra = null)
    {
        var bh = behavior is null ? "" : $",\"behavior\":\"{behavior}\"";
        Write(mod, "blocks", name + ".json", "{\"id\":\"" + mod + ":" + name + "\",\"color\":[1,2,3]" + bh + (extra is null ? "" : "," + extra) + "}");
    }

    // ---- #116: 効果の無い行動定義を指すブロック ----

    [Fact]
    public void EffectFreeBehavior_WarnsWhenBlockUsesIt()
    {
        Write("m", "behaviors", "empty.json", EmptyBehavior);
        WriteBlock("m", "blk", "m:empty");

        var (report, blocks, _) = Load();

        Assert.True(blocks.TryIdOf("m:blk", out _), "ブロックは登録される（警告に留める）");
        Assert.Contains(report.Warnings, w => w.Contains("m:empty") && w.Contains("効果が無い"));
    }

    [Fact]
    public void BehaviorWithSignal_DoesNotWarnAsEffectFree()
    {
        Write("m", "behaviors", "sig.json",
            "{\"id\":\"m:sig\",\"initial\":\"a\",\"states\":{\"a\":{\"signal\":3,\"transitions\":[]}}}");
        WriteBlock("m", "blk", "m:sig");

        var (report, _, _) = Load();

        Assert.DoesNotContain(report.Warnings, w => w.Contains("効果が無い"));
    }

    [Fact]
    public void BehaviorWithOnEnterEffect_DoesNotWarnAsEffectFree()
    {
        Write("m", "behaviors", "rep.json",
            "{\"id\":\"m:rep\",\"initial\":\"a\",\"states\":{\"a\":{\"on_enter\":[{\"replace\":{\"block\":\"m:blk\"}}],\"transitions\":[]}}}");
        WriteBlock("m", "blk", "m:rep");

        var (report, _, _) = Load();

        Assert.DoesNotContain(report.Warnings, w => w.Contains("効果が無い"));
    }

    // ---- #130: 形の無いブロックに behavior を付けること自体は正しい（base:clock・base:fire などがそう）。警告しない ----

    [Fact]
    public void ShapelessBlockWithBehavior_IsNotWarned()
    {
        Write("m", "behaviors", "sig.json",
            "{\"id\":\"m:sig\",\"initial\":\"a\",\"states\":{\"a\":{\"signal\":3,\"transitions\":[]}}}");
        WriteBlock("m", "blk", "m:sig");

        var (report, blocks, _) = Load();

        Assert.True(blocks.TryIdOf("m:blk", out _));
        Assert.Empty(report.Warnings);
    }

    // ---- #149: clear も pull も無い retract は何もしないので、読み込み時に警告する ----

    [Fact]
    public void RetractWithoutClearAndPull_WarnsAtLoad()
    {
        Write("m", "behaviors", "r.json",
            "{\"id\":\"m:r\",\"initial\":\"a\",\"states\":{\"a\":{\"on_enter\":[{\"retract\":{\"dir\":\"north\"}}],\"transitions\":[]}}}");

        var (report, _, _) = Load();

        Assert.Contains(report.Warnings, w => w.Contains("retract") && w.Contains("何もしません"));
    }

    [Fact]
    public void RetractPullOnlyWithoutClear_IsValidAndNotWarned()
    {
        // clear を省いて pull だけ使うのは正規の書き方（c1 が空気のときだけ c2 を引く）
        Write("m", "behaviors", "r.json",
            "{\"id\":\"m:r\",\"initial\":\"a\",\"states\":{\"a\":{\"on_enter\":[{\"retract\":{\"dir\":\"north\",\"pull\":1}}],\"transitions\":[]}}}");

        var (report, _, _) = Load();

        Assert.DoesNotContain(report.Warnings, w => w.Contains("何もしません"));
    }

    // ---- #141 項目 1: push.fill の未知の ID は読み込み時に警告し、作用だけ捨てる（既に実装済みの確認） ----

    [Fact]
    public void PushWithUnknownFill_WarnsAtLoad()
    {
        Write("m", "behaviors", "p.json",
            "{\"id\":\"m:p\",\"initial\":\"a\",\"states\":{\"a\":{\"on_enter\":[{\"push\":{\"dir\":\"front\",\"limit\":1,\"fill\":\"m:none\",\"ticks\":1}}],\"transitions\":[]}}}");

        var (report, _, _) = Load();

        Assert.Contains(report.Warnings, w => w.Contains("push.fill が存在しないブロック") && w.Contains("m:none"));
    }

    // ---- #104: 隣の形が向きを持たないのに when.facing を書いた腕は、一度も出ないので警告する ----

    private const string HostShape =
        "\"shape\":{\"group\":\"host\",\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]},"
        + "\"arms\":[{\"min\":[0.75,0.375,0.375],\"max\":[1,0.625,0.625],\"when\":{\"neighbor_group\":\"nb\",\"dir\":\"east\",\"facing\":\"north\"}}]}";

    [Fact]
    public void ArmFacingNeighborWithoutFacingShape_Warns()
    {
        WriteBlock("m", "host", extra: HostShape);
        WriteBlock("m", "nb", extra: "\"shape\":{\"group\":\"nb\",\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]}}");

        var (report, blocks, _) = Load();

        Assert.True(blocks.TryIdOf("m:host", out _), "腕を持つブロックが登録されていること（そうでないと警告の検査が空振りする）");
        Assert.Contains(report.Warnings, w => w.Contains("when.facing") && w.Contains("nb"));
    }

    [Fact]
    public void ArmFacingNeighborWithFacingShape_IsNotWarned()
    {
        WriteBlock("m", "host", extra: HostShape);
        WriteBlock("m", "nb", extra: "\"shape\":{\"group\":\"nb\",\"facing\":true,\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]}}");

        var (report, _, _) = Load();

        Assert.DoesNotContain(report.Warnings, w => w.Contains("when.facing"));
    }

    // ---- #105: 同じ ID を 2 つの mod が定義したら、名前順で先の mod の定義を使い、後の定義は読み飛ばしと警告する（現行の挙動の固定） ----

    [Fact]
    public void DuplicateBlockId_KeepsFirstModAndWarnsWithKeptFile()
    {
        Write("aaa", "blocks", "stone.json", "{\"id\":\"base:stone\",\"color\":[9,9,9]}");
        Write("base", "blocks", "stone.json", "{\"id\":\"base:stone\",\"color\":[1,1,1]}");

        var (report, blocks, _) = Load();

        Assert.True(blocks.TryIdOf("base:stone", out var id));
        Assert.Equal(new Color32(9, 9, 9), blocks.Get(id).Color);
        Assert.Contains(report.Warnings, w => w.Contains("ブロック ID が重複しています: base:stone") && w.Contains("aaa") && w.Contains("読み飛ばします"));
    }
}
