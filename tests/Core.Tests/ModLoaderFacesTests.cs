using System.IO;
using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

// ModLoader の面ごとの絵（textures: top / side / bottom）の解決。不正な面はその面だけ既定へ戻す。
public class ModLoaderFacesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "modfaces_" + Guid.NewGuid().ToString("N"));

    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    private string Put(string mod, string sub, string file, string text)
    {
        var dir = Path.Combine(_root, mod, sub);
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, file);
        File.WriteAllText(path, text);
        return path;
    }

    private string PutPng(string mod, string name)
    {
        var dir = Path.Combine(_root, mod, "textures");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".png");
        File.WriteAllBytes(path, PngEncoder.Encode(new byte[1024], 16, 16));
        return path;
    }

    private static string Block(string id, string textures) =>
        $$"""{ "id": "{{id}}", "opaque": true, "color": [128, 128, 128], "textures": {{textures}} }""";

    private (ModLoader Loader, LoadReport Report, BlockRegistry Blocks) Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var loader = new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry(), new StructureLibrary());
        loader.LoadMods(_root);
        return (loader, report, blocks);
    }

    [Fact]
    public void Faces_AllArtFound_RegisteredAndPathsRecorded()
    {
        PutPng("sample", "ft");
        PutPng("sample", "fs");
        PutPng("sample", "fd");
        Put("sample", "blocks", "a.json", Block("sample:a", """{"top":"art:ft","side":"art:fs","bottom":"art:fd"}"""));
        var (loader, report, blocks) = Load();
        Assert.Empty(report.Warnings);
        var faces = blocks.Get(blocks.IdOf("sample:a")).Faces;
        Assert.NotNull(faces);
        Assert.Equal("art:ft", faces!.Top);
        Assert.Equal("art:fs", faces.Side);
        Assert.Equal("art:fd", faces.Bottom);
        Assert.Equal(new[] { "ft", "fs", "fd" }, blocks.ArtTextureNames);
        Assert.Equal(Path.Combine(_root, "sample", "textures", "ft.png"), loader.ArtTexturePaths["ft"]);
        Assert.Equal(Path.Combine(_root, "sample", "textures", "fs.png"), loader.ArtTexturePaths["fs"]);
        Assert.Equal(Path.Combine(_root, "sample", "textures", "fd.png"), loader.ArtTexturePaths["fd"]);
    }

    [Fact]
    public void Faces_MissingPng_OnlyThatFaceFallsBack()
    {
        PutPng("sample", "ft");
        PutPng("sample", "fd");
        Put("sample", "blocks", "a.json", Block("sample:a", """{"top":"art:ft","side":"art:fs","bottom":"art:fd"}"""));
        var (loader, report, blocks) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains("textures.side", w);
        Assert.True(blocks.TryIdOf("sample:a", out var id));
        var faces = blocks.Get(id).Faces;
        Assert.NotNull(faces);
        Assert.Null(faces!.Side);
        Assert.Equal("art:ft", faces.Top);
        Assert.Equal("art:fd", faces.Bottom);
        Assert.Equal(new[] { "ft", "fd" }, blocks.ArtTextureNames);
        Assert.False(loader.ArtTexturePaths.ContainsKey("fs"));
    }

    [Fact]
    public void Faces_UnknownPattern_OnlyThatFaceFallsBack()
    {
        Put("sample", "blocks", "a.json", Block("sample:a", """{"top":"grain","bottom":"marble"}"""));
        var (_, report, blocks) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains("textures.bottom", w);
        Assert.Contains("marble", w);
        Assert.True(blocks.TryIdOf("sample:a", out var id));
        var faces = blocks.Get(id).Faces;
        Assert.NotNull(faces);
        Assert.Null(faces!.Bottom);
        Assert.Equal("grain", faces.Top);
    }

    [Fact]
    public void Faces_ExceedCapacity_DropsAllFaces()
    {
        for (int i = 1; i <= 10; i++)
        {
            PutPng("sample", $"n{i}");
            Put("sample", "blocks", $"a{i:00}.json", $$"""{ "id": "sample:n{{i}}", "opaque": true, "color": [1, 2, 3], "texture": "art:n{{i}}" }""");
        }
        PutPng("sample", "p1");
        PutPng("sample", "p2");
        PutPng("sample", "p3");
        Put("sample", "blocks", "z.json", Block("sample:z", """{"top":"art:p1","side":"art:p2","bottom":"art:p3"}"""));
        var (_, report, blocks) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains("絵の升は最大 11 個です", w);
        Assert.True(blocks.TryIdOf("sample:z", out var id));
        Assert.Null(blocks.Get(id).Faces);
        Assert.Equal(10, blocks.ArtTextureNames.Count);
    }

    [Fact]
    public void Faces_FullSetPlusTexture_TextureNotCounted_BlockLoads()
    {
        // 絵 8 個（升の残り 3）。面 3 つ（新しい絵 p1〜p3）と、面に使われない texture（ghost）を持つ block は入る。
        for (int i = 1; i <= 8; i++)
        {
            PutPng("sample", $"n{i}");
            Put("sample", "blocks", $"a{i:00}.json", $$"""{ "id": "sample:n{{i}}", "opaque": true, "color": [1, 2, 3], "texture": "art:n{{i}}" }""");
        }
        PutPng("sample", "ghost");
        PutPng("sample", "p1");
        PutPng("sample", "p2");
        PutPng("sample", "p3");
        Put("sample", "blocks", "z.json", """{ "id": "sample:z", "opaque": true, "color": [1, 2, 3], "texture": "art:ghost", "textures": { "top": "art:p1", "side": "art:p2", "bottom": "art:p3" } }""");
        var (_, report, blocks) = Load();
        // #481: 使われない texture は黙って捨てず、理由を 1 件だけ警告する（block は入る）
        var w = Assert.Single(report.Warnings);
        Assert.Contains("texture", w);
        Assert.Contains("art:ghost", w);
        Assert.True(blocks.TryIdOf("sample:z", out var id));
        var faces = blocks.Get(id).Faces;
        Assert.NotNull(faces);
        Assert.Equal("art:p1", faces!.Top);
        Assert.Equal("art:p2", faces.Side);
        Assert.Equal("art:p3", faces.Bottom);
        Assert.Equal(11, blocks.ArtTextureNames.Count);
        Assert.DoesNotContain("ghost", blocks.ArtTextureNames);
    }

    [Fact]
    public void Faces_OneFaceMissingPlusTexture_TextureKeptAndUsed()
    {
        // 面の 1 つが無効なら、その面は texture で描くので texture は捨てない。
        PutPng("sample", "base");
        PutPng("sample", "p1");
        PutPng("sample", "p3");
        Put("sample", "blocks", "z.json", """{ "id": "sample:z", "opaque": true, "color": [1, 2, 3], "texture": "art:base", "textures": { "top": "art:p1", "side": "art:p2", "bottom": "art:p3" } }""");
        var (loader, report, blocks) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains("textures.side", w);
        Assert.True(blocks.TryIdOf("sample:z", out var id));
        var def = blocks.Get(id);
        Assert.Equal("art:base", def.Texture);
        Assert.Null(def.Faces!.Side);
        Assert.Contains("base", blocks.ArtTextureNames);
        Assert.Equal(Path.Combine(_root, "sample", "textures", "base.png"), loader.ArtTexturePaths["base"]);
    }

    [Fact]
    public void Faces_AllFacesFail_FacesIsNull()
    {
        Put("sample", "blocks", "a.json", Block("sample:a", """{"top":"art:x1","side":"art:x2","bottom":"art:x3"}"""));
        var (_, report, blocks) = Load();
        Assert.Equal(3, report.Warnings.Count);
        Assert.True(blocks.TryIdOf("sample:a", out var id));
        Assert.Null(blocks.Get(id).Faces);
    }

    [Fact]
    public void Faces_UnknownFaceKey_BlockRejectedWithWarning()
    {
        PutPng("sample", "ft");
        Put("sample", "blocks", "a.json", Block("sample:a", """{"front":"art:ft"}"""));
        var (_, report, blocks) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains("未知のキーです: front", w);
        Assert.False(blocks.TryIdOf("sample:a", out _));
    }

    [Fact]
    public void Faces_SinglePngReusedAcrossBlocks_CountedOnce()
    {
        PutPng("sample", "ft");
        Put("sample", "blocks", "x.json", Block("sample:x", """{"top":"art:ft"}"""));
        Put("sample", "blocks", "y.json", Block("sample:y", """{"top":"art:ft"}"""));
        var (loader, report, blocks) = Load();
        Assert.Empty(report.Warnings);
        Assert.Equal(new[] { "ft" }, blocks.ArtTextureNames);
        Assert.Equal(Path.Combine(_root, "sample", "textures", "ft.png"), loader.ArtTexturePaths["ft"]);
    }
}
