using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

public class Issue132BlockFolderWarningsTests : ModWorkerTempMod
{
    // ---- #132: 書き間違いが画面に出ない入力のうち、読み込みで拒否・警告されることを固定する
    [Fact]
    public void Issue132_BlockIdDuplicate_WarnsWithFile()
    {
        Write("blocks", "first.json", OkBlock);
        Write("blocks", "second.json", OkBlock);
        var (_, report, _, _, _) = Load();
        Assert.Contains(report.Warnings, w => w.Contains("重複") && (w.Contains("first.json") || w.Contains("second.json")));
    }

    [Fact]
    public void Issue132_NonJsonFileInBlocks_WarnsWithFile()
    {
        Write("blocks", "notes.txt", OkBlock);
        var (_, report, blocks, _, _) = Load();
        Assert.False(blocks.TryIdOf("m:b", out _));
        Assert.Contains(report.Warnings, w => w.Contains("notes.txt"));
    }

    [Fact]
    public void Issue132_SubfolderInBlocks_WarnsWithFile()
    {
        Write(Path.Combine("blocks", "sub"), "s.json", OkBlock);
        var (_, report, blocks, _, _) = Load();
        Assert.False(blocks.TryIdOf("m:b", out _));
        Assert.Contains(report.Warnings, w => w.Contains("sub"));
    }

    [Fact]
    public void Issue132_TopLevelDuplicateKeyInBlock_IsRejectedWithWarning()
    {
        Write("blocks", "dup.json", "{\"id\":\"m:b\",\"color\":[1,2,3],\"movable\":false,\"movable\":true}");
        var (_, report, blocks, _, _) = Load();
        Assert.False(blocks.TryIdOf("m:b", out _));
        Assert.Contains(report.Warnings, w => w.Contains("dup.json") && w.Contains("キーが重複"));
    }
}
