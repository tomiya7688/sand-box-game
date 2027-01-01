using SandBox.Core;

namespace Core.Tests;

/// <summary>mods フォルダの欠けた入力（空の名前空間、空の JSON、JSON 以外のファイル）の扱いを確かめる。</summary>
public class ModFolderEdgeTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "modfolder_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    [Fact]
    public void NamespaceFolderWithNoSubfolders_LoadsWithoutError()
    {
        // mods/empty/ が空（blocks/ などの下位フォルダが一つも無い）
        Directory.CreateDirectory(Path.Combine(_tmp, "empty"));
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();

        new ModLoader(blocks, items, report).LoadMods(_tmp);

        Assert.Empty(report.Warnings);
        Assert.False(blocks.TryIdOf("empty:anything", out _));
    }

    [Fact]
    public void EmptyJsonFileInBlocks_IsReportedAndNotRegistered()
    {
        var dir = Path.Combine(_tmp, "x", "blocks");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "empty.json"), "");
        var report = new LoadReport();
        var blocks = new BlockRegistry();

        new ModLoader(blocks, new ItemRegistry(), report).LoadMods(_tmp);

        // 空の JSON は解析できないので警告が一つ出て、ブロックは登録されない
        Assert.Single(report.Warnings);
        Assert.Contains("empty.json", report.Warnings[0]);
        Assert.False(blocks.TryIdOf("x:empty", out _));
    }

    [Fact]
    public void NonJsonFileInBlocks_IsIgnoredWithWarning()
    {
        var dir = Path.Combine(_tmp, "x", "blocks");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "notes.txt"), "{ not a block }");
        File.WriteAllText(Path.Combine(dir, "readme.md"), "# memo");
        var report = new LoadReport();
        var blocks = new BlockRegistry();

        new ModLoader(blocks, new ItemRegistry(), report).LoadMods(_tmp);

        // 読まないことは同じだが、黙って消えないよう警告する（#132）
        Assert.False(blocks.TryIdOf("x:notes", out _));
        Assert.False(blocks.TryIdOf("x:readme", out _));
        Assert.Contains(report.Warnings, w => w.Contains("notes.txt"));
        Assert.Contains(report.Warnings, w => w.Contains("readme.md"));
    }
}
