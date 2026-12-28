using System.IO;
using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

// ModLoader の texture（単一のパターン名）の検査。面（textures）が 3 つとも揃っていても、texture の未知のパターンは警告する（#487）。
public class ModLoaderTextureWarningTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "modtex_" + Guid.NewGuid().ToString("N"));

    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    private void Put(string mod, string sub, string file, string text)
    {
        var dir = Path.Combine(_root, mod, sub);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, file), text);
    }

    private void PutPng(string mod, string name)
    {
        var dir = Path.Combine(_root, mod, "textures");
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), PngEncoder.Encode(new byte[1024], 16, 16));
    }

    private (LoadReport Report, BlockRegistry Blocks) Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var loader = new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry(), new StructureLibrary());
        loader.LoadMods(_root);
        return (report, blocks);
    }

    [Fact]
    public void UnknownTexture_WithValidFaces_WarnsOnce_NamingKeyAndValue()
    {
        PutPng("sample", "ft");
        PutPng("sample", "fs");
        PutPng("sample", "fd");
        Put("sample", "blocks", "z.json", """{ "id": "sample:z", "opaque": true, "color": [1, 2, 3], "texture": "marble", "textures": { "top": "art:ft", "side": "art:fs", "bottom": "art:fd" } }""");
        var (report, blocks) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains("texture", w);
        Assert.Contains("marble", w);
        Assert.True(blocks.TryIdOf("sample:z", out _));
    }

    // #481: 面（textures）が 3 つとも揃うと texture は描画に使われない。黙って捨てず、警告で原因を示す
    [Fact]
    public void KnownTexture_WithValidFaces_WarnsThatTextureIsUnused()
    {
        PutPng("sample", "ft");
        PutPng("sample", "fs");
        PutPng("sample", "fd");
        Put("sample", "blocks", "z.json", """{ "id": "sample:z", "opaque": true, "color": [1, 2, 3], "texture": "grain", "textures": { "top": "art:ft", "side": "art:fs", "bottom": "art:fd" } }""");
        var (report, blocks) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains("texture", w);
        Assert.Contains("grain", w);
        Assert.True(blocks.TryIdOf("sample:z", out _));
    }
}
