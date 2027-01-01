using System.IO;
using ModCheck;
using SandBox.Core;

namespace Core.Tests;

/// <summary>ModCheck new（MOD の雛形作成、#232）。作った雛形が読み込めて警告が出ないことを確かめる。</summary>
public class ModCheckNewTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "modcheck_new_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    private (int Code, string Output) Run(params string[] args)
    {
        using var sw = new StringWriter();
        var code = ModCheckRunner.Run(args, sw);
        return (code, sw.ToString());
    }

    private string Out(string name = "mods") => Path.Combine(_tmp, name);

    private static (LoadReport report, BlockRegistry blocks, ItemRegistry items, Dictionary<string, string> art) Load(string root)
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        var loader = new ModLoader(blocks, items, report, new BehaviorRegistry(), new AnimationRegistry());
        loader.LoadMods(root);
        return (report, blocks, items, loader.ArtTexturePaths.ToDictionary(p => p.Key, p => p.Value));
    }

    [Fact]
    public void New_CreatesLoadableMod_WithoutWarnings()
    {
        var (code, output) = Run("new", "mymod", Out());

        Assert.Equal(0, code);
        Assert.Contains("問題はありません", output);
        var mod = Path.Combine(Out(), "mymod");
        Assert.True(File.Exists(Path.Combine(mod, "blocks", "mymod.json")));
        Assert.True(File.Exists(Path.Combine(mod, "items", "mymod_item.json")));
        Assert.True(File.Exists(Path.Combine(mod, "textures", "mymod.png")));
        Assert.True(File.Exists(Path.Combine(mod, "textures", "mymod.art.json")));

        var (report, blocks, items, art) = Load(Out());
        Assert.Empty(report.Warnings);
        Assert.True(blocks.TryIdOf("mymod:mymod", out _));
        Assert.True(art.ContainsKey("mymod"));
    }

    [Fact]
    public void New_PngIsValidRgba32x32()
    {
        Run("new", "mymod", Out());

        var png = File.ReadAllBytes(Path.Combine(Out(), "mymod", "textures", "mymod.png"));
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, png.Take(8).ToArray());
        // IHDR の幅・高さ（ファイル内の 16〜23 バイト目）
        Assert.Equal(new byte[] { 0, 0, 0, 32, 0, 0, 0, 32 }, png.Skip(16).Take(8).ToArray());
        Assert.Equal(6, png[25]); // RGBA
        // IEND で終わる
        Assert.Equal(new byte[] { 0x49, 0x45, 0x4E, 0x44 }, png.Skip(png.Length - 8).Take(4).ToArray());
    }

    [Fact]
    public void New_DoesNotOverwriteExistingFile()
    {
        var blockPath = Path.Combine(Out(), "mymod", "blocks", "mymod.json");
        Directory.CreateDirectory(Path.GetDirectoryName(blockPath)!);
        File.WriteAllText(blockPath, "keep me");

        var (code, output) = Run("new", "mymod", Out());

        Assert.Equal(2, code);
        Assert.Contains("上書きしません", output);
        Assert.Equal("keep me", File.ReadAllText(blockPath));
        // 1 つでも在れば何も書かない
        Assert.False(File.Exists(Path.Combine(Out(), "mymod", "items", "mymod_item.json")));
    }

    [Theory]
    [InlineData("Bad-Name")]
    [InlineData("Upper")]
    [InlineData("a:b")]
    public void New_InvalidName_ReturnsTwo(string name)
    {
        var (code, output) = Run("new", name, Out());

        Assert.Equal(2, code);
        Assert.Contains("名前が不正", output);
        Assert.False(Directory.Exists(Path.Combine(Out(), name)));
    }

    [Fact]
    public void New_NoName_ReturnsTwoWithUsage()
    {
        var (code, output) = Run("new");

        Assert.Equal(2, code);
        Assert.Contains("使い方", output);
    }

    [Fact]
    public void New_FromBase_CopiesBlockAndArtUnderNewName()
    {
        // 元の mod（base）を出力先に用意する
        var baseMod = Path.Combine(Out(), "base");
        Directory.CreateDirectory(Path.Combine(baseMod, "blocks"));
        Directory.CreateDirectory(Path.Combine(baseMod, "textures"));
        File.WriteAllText(Path.Combine(baseMod, "blocks", "stone.json"),
            "{ \"id\": \"base:stone\", \"opaque\": true, \"color\": [128, 128, 128], \"texture\": \"art:stone\" }");
        var pngBytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 1, 2, 3 };
        File.WriteAllBytes(Path.Combine(baseMod, "textures", "stone.png"), pngBytes);
        File.WriteAllText(Path.Combine(baseMod, "textures", "stone.art.json"), "{\"format\":\"sandbox-art\"}");

        var (code, output) = Run("new", "mymod", "--from", "base:stone", Out());

        Assert.Equal(0, code);
        var mod = Path.Combine(Out(), "mymod");
        var block = File.ReadAllText(Path.Combine(mod, "blocks", "mymod.json"));
        Assert.Contains("\"mymod:mymod\"", block);
        Assert.Contains("\"art:mymod\"", block);
        Assert.Equal(pngBytes, File.ReadAllBytes(Path.Combine(mod, "textures", "mymod.png")));
        Assert.True(File.Exists(Path.Combine(mod, "textures", "mymod.art.json")));
        Assert.Contains("問題はありません", output);
    }

    [Fact]
    public void New_FromBaseWithFaces_RenamesEachArtName()
    {
        var baseMod = Path.Combine(Out(), "base");
        Directory.CreateDirectory(Path.Combine(baseMod, "blocks"));
        Directory.CreateDirectory(Path.Combine(baseMod, "textures"));
        File.WriteAllText(Path.Combine(baseMod, "blocks", "log.json"),
            "{ \"id\": \"base:log\", \"opaque\": true, \"color\": [1, 2, 3], \"textures\": { \"top\": \"art:log_top\", \"side\": \"art:log_side\", \"bottom\": \"art:log_top\" } }");
        File.WriteAllBytes(Path.Combine(baseMod, "textures", "log_top.png"), new byte[] { 1 });
        File.WriteAllBytes(Path.Combine(baseMod, "textures", "log_side.png"), new byte[] { 2 });

        var (code, _) = Run("new", "mymod", "--from", "base:log", Out());

        Assert.Equal(0, code);
        var mod = Path.Combine(Out(), "mymod");
        var block = File.ReadAllText(Path.Combine(mod, "blocks", "mymod.json"));
        Assert.Contains("\"top\": \"art:mymod\"", block);
        Assert.Contains("\"side\": \"art:mymod_2\"", block);
        Assert.Contains("\"bottom\": \"art:mymod\"", block);
        Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(Path.Combine(mod, "textures", "mymod_2.png")));
    }

    [Fact]
    public void New_FromMissingBlock_ReturnsTwoAndWritesNothing()
    {
        var (code, output) = Run("new", "mymod", "--from", "base:nope", Out());

        Assert.Equal(2, code);
        Assert.Contains("見つかりません", output);
        Assert.False(Directory.Exists(Path.Combine(Out(), "mymod")));
    }
}
