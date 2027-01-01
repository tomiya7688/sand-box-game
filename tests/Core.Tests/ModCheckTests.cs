using System.IO;
using ModCheck;

namespace Core.Tests;

/// <summary>ModCheck（mods フォルダの検証ツール）の終了コードと出力を調べる。</summary>
public class ModCheckTests
{
    private static string Data(string name) => Path.Combine(AppContext.BaseDirectory, "TestData", name);

    private static (int Code, string Output) Run(params string[] args)
    {
        using var sw = new StringWriter();
        var code = ModCheckRunner.Run(args, sw);
        return (code, sw.ToString());
    }

    private static string[] Lines(string output) =>
        output.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToArray();

    [Fact]
    public void Run_CleanMods_ReturnsZero()
    {
        var (code, output) = Run(Data("mods"));

        Assert.Equal(0, code);
        Assert.Contains("問題はありません", output);
    }

    [Fact]
    public void Run_BrokenMods_ReturnsOneAndPrintsWarnings()
    {
        var (code, output) = Run(Data("mods_bad"));

        Assert.Equal(1, code);
        var lines = Lines(output);
        Assert.Contains(lines, l => l.StartsWith("警告: ") && l.Contains("broken.json"));
        var last = lines[^1];
        Assert.StartsWith("警告 ", last);
        Assert.EndsWith(" 件", last);
    }

    [Fact]
    public void Run_MissingFolder_ReturnsTwo()
    {
        // 存在しないフォルダは引数の誤り（終了コード 2）。警告 1 件（1）とは区別する（#203）。
        var missing = Path.Combine(AppContext.BaseDirectory, "no_such_mods_" + Guid.NewGuid().ToString("N"));

        var (code, output) = Run(missing);

        Assert.Equal(2, code);
        Assert.Contains("mods フォルダがありません", output);
    }

    [Fact]
    public void Run_NoArgs_ReturnsTwoAndPrintsUsage()
    {
        var (codeNone, outputNone) = Run();
        Assert.Equal(2, codeNone);
        Assert.Contains("使い方", outputNone);

        var (codeTwo, outputTwo) = Run("a", "b");
        Assert.Equal(2, codeTwo);
        Assert.Contains("使い方", outputTwo);
    }

    [Fact]
    public void Run_BrokenStructure_ReturnsOneAndPrintsBoth()
    {
        var (code, output) = Run(Data("mods_bad_structure"));

        Assert.Equal(1, code);
        var lines = Lines(output);
        Assert.Contains(lines, l => l.StartsWith("警告: ") && l.Contains("broken.json"));
        Assert.Contains(lines, l => l.StartsWith("警告: ") && l.Contains("nope.json"));
        Assert.Equal("警告 2 件", lines[^1]);
    }

    [Fact]
    public void Run_CleanStructure_ReturnsZero()
    {
        var (code, output) = Run(Data("mods_structures"));

        Assert.Equal(0, code);
        Assert.Contains("問題はありません", output);
    }

    [Fact]
    public void Run_MissingTerrainBlocks_ReturnsOneAndNamesEachDefinition()
    {
        var (code, output) = Run(Data("mods_missing_terrain_block"));

        Assert.Equal(1, code);
        var lines = Lines(output);
        Assert.Contains(lines, l => l.StartsWith("警告: ") && l.Contains("tmod:missing_ore") && l.Contains("tmod:no_such_ore_block"));
        Assert.Contains(lines, l => l.StartsWith("警告: ") && l.Contains("tmod:missing_worldgen") && l.Contains("tmod:no_such_stone"));
        Assert.Contains(lines, l => l.StartsWith("警告: ") && l.Contains("tmod:missing_worldgen") && l.Contains("tmod:no_such_water"));
        Assert.Contains(lines, l => l.StartsWith("警告: ") && l.Contains("tmod:missing_worldgen") && l.Contains("tmod:no_such_sand"));
        Assert.Contains(lines, l => l.StartsWith("警告: ") && l.Contains("tmod:missing_biome") && l.Contains("tmod:no_such_top"));
        Assert.Contains(lines, l => l.StartsWith("警告: ") && l.Contains("tmod:missing_biome") && l.Contains("tmod:no_such_filler"));
    }
}
