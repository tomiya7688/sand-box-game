using SandBox.Core;

namespace Core.Tests;

/// <summary>#203: mods 直下の JSON・綴りの違うフォルダを、黙って無視せず警告する。</summary>
public class ModCheckIgnoredEntryTests : IDisposable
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

    private const string Brick = "{ \"id\": \"a:brick\", \"opaque\": true, \"color\": [1, 2, 3] }";

    // ---- #203: 読み飛ばされるファイルと、綴りの違うフォルダを警告する ----

    [Fact]
    public void MisspelledBlockFolder_Warns()
    {
        Write("a/block/brick.json", Brick);

        var (report, blocks) = Load();

        Assert.False(blocks.TryIdOf("a:brick", out _));
        Assert.Contains(report.Warnings, w => w.Contains("block") && w.Contains("読み込まれません"));
    }

    [Fact]
    public void JsonDirectlyInModFolder_Warns()
    {
        Write("a/brick.json", Brick);

        var (report, blocks) = Load();

        Assert.False(blocks.TryIdOf("a:brick", out _));
        Assert.Contains(report.Warnings, w => w.Contains("brick.json") && w.Contains("読み込まれません"));
    }

    [Fact]
    public void JsonDirectlyInModsRoot_Warns()
    {
        Write("brick.json", Brick);

        var (report, _) = Load();

        Assert.Contains(report.Warnings, w => w.Contains("brick.json") && w.Contains("読み込まれません"));
    }

    [Fact]
    public void KnownFoldersAndHiddenFiles_DoNotWarn()
    {
        Write("a/blocks/brick.json", Brick);
        Write("a/.DS_Store.json", "not json");
        Write("a/textures/readme.txt", "x");

        var (report, blocks) = Load();

        Assert.True(blocks.TryIdOf("a:brick", out _));
        Assert.DoesNotContain(report.Warnings, w => w.Contains("読み込まれません"));
    }
}
