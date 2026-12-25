using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// mod のファイル探索（ModLoader.JsonFiles）でファイル名の境界を固定する。
// 規則（ModLoader のコメントどおり）: "." で始まる隠しファイルは読まない、拡張子 .json は大文字小文字を区別しない、
// 非 ASCII の名前も読む、フォルダは読まない、空ファイルは警告して落ちない。
public class ModFileNameEdgeTests : IDisposable
{
    private const string Stone = """{ "id": "base:stone", "opaque": true, "color": [128, 128, 128] }""";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "modedge_" + Guid.NewGuid().ToString("N"));

    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    private string BlocksDir(string mod = "base")
    {
        var dir = Path.Combine(_root, mod, "blocks");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private (BlockRegistry Blocks, LoadReport Report) Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report).LoadMods(_root);
        return (blocks, report);
    }

    [Fact]
    public void UpperCaseJsonExtension_IsLoaded()
    {
        File.WriteAllText(Path.Combine(BlocksDir(), "Block.JSON"), Stone);
        var (blocks, report) = Load();
        Assert.True(blocks.TryIdOf("base:stone", out _));
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void DotInMiddleOfName_JsonExtensionStillLoads()
    {
        // 隠しファイル（先頭が "."）ではないので読む。ModLoader のコメントの規則どおり。
        File.WriteAllText(Path.Combine(BlocksDir(), "a.foo.json"), Stone);
        var (blocks, report) = Load();
        Assert.True(blocks.TryIdOf("base:stone", out _));
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void LeadingDotHiddenFile_IsSkippedSilently()
    {
        File.WriteAllText(Path.Combine(BlocksDir(), ".foo.json"), Stone);
        var (blocks, report) = Load();
        Assert.False(blocks.TryIdOf("base:stone", out _));
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void EmptyJsonFile_WarnsAndDoesNotCrash()
    {
        File.WriteAllText(Path.Combine(BlocksDir(), "empty.json"), "");
        File.WriteAllText(Path.Combine(BlocksDir(), "zz_stone.json"), Stone);
        var (blocks, report) = Load();
        Assert.NotEmpty(report.Warnings);
        Assert.True(blocks.TryIdOf("base:stone", out _));
    }

    [Fact]
    public void NonAsciiFileName_IsLoaded()
    {
        File.WriteAllText(Path.Combine(BlocksDir(), "木.json"), Stone);
        var (blocks, report) = Load();
        Assert.True(blocks.TryIdOf("base:stone", out _));
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void FolderNamedLikeJson_IsSkippedWithoutCrashing()
    {
        Directory.CreateDirectory(Path.Combine(BlocksDir(), "x.json"));
        File.WriteAllText(Path.Combine(BlocksDir(), "zz_stone.json"), Stone);
        var (blocks, report) = Load();
        Assert.True(blocks.TryIdOf("base:stone", out _));
        Assert.Empty(report.Warnings);
    }
}
