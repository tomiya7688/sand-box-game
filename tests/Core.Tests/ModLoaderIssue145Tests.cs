using System.IO;
using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

// Issue #145: 読み込みの不一致の修正。
// (a) 絵の PNG は拡張子の大文字小文字を区別しない（JSON 側の .json 判定と同じ）。
// (b) macOS の AppleDouble（"._" で始まるファイル）は定義として読まない。
// (c) mods フォルダが空のときは警告を 1 件出す。
public class ModLoaderIssue145Tests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "modissue145_" + Guid.NewGuid().ToString("N"));

    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    private string Put(string mod, string sub, string file, string text)
    {
        var dir = Path.Combine(_root, mod, sub);
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, file);
        File.WriteAllText(path, text);
        return path;
    }

    private string PutPng(string mod, string file)
    {
        var dir = Path.Combine(_root, mod, "textures");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, file);
        File.WriteAllBytes(path, PngEncoder.Encode(new byte[1024], 16, 16));
        return path;
    }

    private static string Block(string id, string texture) =>
        $$"""{ "id": "{{id}}", "opaque": true, "color": [128, 128, 128], "texture": "{{texture}}" }""";

    private (ModLoader Loader, LoadReport Report, BlockRegistry Blocks) Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var loader = new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry(), new StructureLibrary());
        loader.LoadMods(_root);
        return (loader, report, blocks);
    }

    [Fact]
    public void ArtPngExtensionInUpperCase_IsFound()
    {
        // JSON 側は拡張子の大文字小文字を無視する（.JSON も読まれる）ので、絵の .PNG も同じく見つける。
        // 名前の部分（stone）は従来どおり完全一致で比べる。
        PutPng("sample", "stone.PNG");
        Put("sample", "blocks", "a.json", Block("sample:a", "art:stone"));
        var (loader, report, blocks) = Load();
        Assert.Empty(report.Warnings);
        Assert.Equal(Path.Combine(_root, "sample", "textures", "stone.PNG"), loader.ArtTexturePaths["stone"]);
        Assert.Equal(new[] { "stone" }, blocks.ArtTextureNames);
    }

    [Fact]
    public void AppleDoubleJsonFile_IsNotLoadedAsDefinition()
    {
        // "._stone.json" は macOS の外付けドライブが作るリソースフォーク。定義として読まず、警告も出さない。
        Put("base", "blocks", "._ghost.json", """{ "id": "base:ghost", "opaque": true, "color": [128, 128, 128] }""");
        Put("base", "blocks", "stone.json", """{ "id": "base:stone", "opaque": true, "color": [128, 128, 128] }""");
        var (_, report, blocks) = Load();
        Assert.Empty(report.Warnings);
        Assert.True(blocks.TryIdOf("base:stone", out _));
        Assert.False(blocks.TryIdOf("base:ghost", out _));
    }

    [Fact]
    public void EmptyModsFolder_ProducesOneWarning()
    {
        Directory.CreateDirectory(_root);
        var (_, report, _) = Load();
        Assert.Single(report.Warnings);
    }
}
