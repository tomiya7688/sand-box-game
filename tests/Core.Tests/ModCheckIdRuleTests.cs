using SandBox.Core;

namespace Core.Tests;

/// <summary>#235・#278: ID の名前空間の規則と、画像の警告の回帰テスト（現状で直っていることを確かめる）。</summary>
public class ModCheckIdRuleTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "modcheck_issue_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    private void Write(string rel, string json)
    {
        var path = Path.Combine(_tmp, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json);
    }

    private (LoadReport report, BlockRegistry blocks) Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry()).LoadMods(_tmp);
        return (report, blocks);
    }

    // ローダーは絵の中身を見ず、ファイルが在ることだけ確かめる
    private void Png(string mod, string name)
    {
        var dir = Path.Combine(_tmp, mod, "textures");
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), new byte[] { 0x89, 0x50, 0x4E, 0x47 });
    }

    // ---- #235: フォルダ名に - を含む mod は、構造物もブロックも ID の規則で止まる ----

    [Fact]
    public void HyphenFolder_BlockIsRejectedWithWarning()
    {
        Write("my-mod/blocks/x.json", "{ \"id\": \"my-mod:x\", \"opaque\": true, \"color\": [1, 2, 3] }");

        var (report, blocks) = Load();

        Assert.False(blocks.TryIdOf("my-mod:x", out _));
        Assert.Contains(report.Warnings, w => w.Contains("my-mod"));
    }

    [Fact]
    public void HyphenFolder_StructureIsRejectedWithWarning()
    {
        Write("my-mod/structures/x.json", "{ \"palette\": {}, \"size\": [1, 1, 1], \"blocks\": [] }");

        var (report, _) = Load();

        Assert.Contains(report.Warnings, w => w.Contains("my-mod"));
    }

    // ---- #278: ブロック ID の名前空間・画像の警告・到達不能 ----

    [Fact]
    public void BlockIdWithUppercaseNamespace_IsRejected()
    {
        Write("Mod/blocks/s.json", "{ \"id\": \"Mod:stone\", \"opaque\": true, \"color\": [1, 2, 3] }");

        var (report, blocks) = Load();

        Assert.False(blocks.TryIdOf("Mod:stone", out _));
        Assert.Contains(report.Warnings, w => w.Contains("s.json"));
    }

    [Fact]
    public void BlockIdNamespaceDiffersFromFolder_IsRejectedOrWarned()
    {
        Write("mod/blocks/s.json", "{ \"id\": \"other:stone\", \"opaque\": true, \"color\": [1, 2, 3] }");

        var (report, _) = Load();

        Assert.Contains(report.Warnings, w => w.Contains("s.json") && w.Contains("other"));
    }

    [Fact]
    public void SharedArtWarning_IsShownOnlyForAdoptedArt()
    {
        // 二つの mod が同じ絵を持つ。先の mod の絵が採用され、後の mod の絵は捨てる、と警告される（採用されたときだけ）。
        Png("a", "x");
        Png("b", "x");
        Write("a/blocks/one.json", "{ \"id\": \"a:one\", \"opaque\": true, \"color\": [1, 2, 3], \"texture\": \"art:x\" }");
        Write("b/blocks/two.json", "{ \"id\": \"b:two\", \"opaque\": true, \"color\": [1, 2, 3], \"texture\": \"art:x\" }");

        var (report, blocks) = Load();

        Assert.True(blocks.TryIdOf("a:one", out _));
        Assert.True(blocks.TryIdOf("b:two", out _));
        var w = Assert.Single(report.Warnings, x => x.Contains("絵 'x'"));
        Assert.Contains("'a'", w);
        Assert.Contains("'b'", w);
    }
}
