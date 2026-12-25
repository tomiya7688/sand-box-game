using System.IO;
using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

// Issue #145: mod フォルダ内のファイル名の扱い。
// (a) 絵の拡張子 .PNG（大文字）は見つかる（警告なし）。絵の名前は小文字の規則（ArtNames、仕様書 §7）なので名前は dirt。
// (b) 隠しファイル（"." で始まる、例: .DS_Store.json）は定義として読まず、警告も出さない。
public class ModFileNameTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "modfilename_" + Guid.NewGuid().ToString("N"));

    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    private string Put(string mod, string sub, string file, string text)
    {
        var dir = Path.Combine(_root, mod, sub);
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, file);
        File.WriteAllText(path, text);
        return path;
    }

    private void PutPng(string mod, string file)
    {
        var dir = Path.Combine(_root, mod, "textures");
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, file), PngEncoder.Encode(new byte[1024], 16, 16));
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
    public void TextureWithUpperCasePngExtension_IsFoundWithoutWarning()
    {
        PutPng("sample", "dirt.PNG");
        Put("sample", "blocks", "dirt.json", Block("sample:dirt", "art:dirt"));
        var (loader, report, blocks) = Load();
        Assert.Empty(report.Warnings);
        Assert.Equal(Path.Combine(_root, "sample", "textures", "dirt.PNG"), loader.ArtTexturePaths["dirt"]);
        Assert.Equal(new[] { "dirt" }, blocks.ArtTextureNames);
    }

    [Fact]
    public void HiddenJsonFile_IsSkippedSilently()
    {
        // .DS_Store.json は隠しファイル。中身が JSON として壊れていても読まず、警告も出さない。
        Put("base", "blocks", ".DS_Store.json", "\0\u0001not json");
        Put("base", "blocks", "stone.json", """{ "id": "base:stone", "opaque": true, "color": [128, 128, 128] }""");
        var (_, report, blocks) = Load();
        Assert.Empty(report.Warnings);
        Assert.True(blocks.TryIdOf("base:stone", out _));
    }
}
