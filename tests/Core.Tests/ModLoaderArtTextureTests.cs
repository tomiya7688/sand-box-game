using System.IO;
using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

// ModLoader の art: 対応。絵の PNG は <mod>/textures/<name>.png を全 mod から探す。
public class ModLoaderArtTextureTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "modart_" + Guid.NewGuid().ToString("N"));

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
    public void ArtInSameMod_IsKept()
    {
        PutPng("sample", "stone2");
        Put("sample", "blocks", "a.json", Block("sample:a", "art:stone2"));
        var (loader, report, blocks) = Load();
        Assert.Empty(report.Warnings);
        Assert.Equal("art:stone2", blocks.Get(blocks.IdOf("sample:a")).Texture);
        Assert.Equal(Path.Combine(_root, "sample", "textures", "stone2.png"), loader.ArtTexturePaths["stone2"]);
        Assert.Equal(new[] { "stone2" }, blocks.ArtTextureNames);
    }

    [Fact]
    public void ArtInOtherMod_IsFoundAcrossMods()
    {
        PutPng("a", "stone2");
        Put("b", "blocks", "a.json", Block("b:a", "art:stone2"));
        var (loader, report, blocks) = Load();
        Assert.Empty(report.Warnings);
        Assert.Equal("art:stone2", blocks.Get(blocks.IdOf("b:a")).Texture);
        Assert.Equal(Path.Combine(_root, "a", "textures", "stone2.png"), loader.ArtTexturePaths["stone2"]);
    }

    [Fact]
    public void MissingPng_WarnsAndClearsTexture()
    {
        Put("sample", "blocks", "a.json", Block("sample:a", "art:missing"));
        var (loader, report, blocks) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains("texture", w);
        Assert.Contains("art:missing", w);
        Assert.True(blocks.TryIdOf("sample:a", out var id));
        Assert.Null(blocks.Get(id).Texture);
        Assert.Empty(blocks.ArtTextureNames);
        Assert.Empty(loader.ArtTexturePaths);
    }

    [Theory]
    [InlineData("art:../x")]
    [InlineData("art:Stone")]
    [InlineData("art:")]
    public void InvalidArtName_FallsBackToUnknownPatternWarning(string texture)
    {
        Put("sample", "blocks", "a.json", Block("sample:a", texture));
        var (_, report, blocks) = Load();
        Assert.Single(report.Warnings);
        Assert.True(blocks.TryIdOf("sample:a", out var id));
        Assert.Null(blocks.Get(id).Texture);
    }

    [Fact]
    public void EleventhArtOk_TwelfthRejected()
    {
        for (int i = 1; i <= 12; i++)
        {
            PutPng("sample", $"n{i}");
            Put("sample", "blocks", $"n{i:00}.json", Block($"sample:n{i}", $"art:n{i}"));
        }
        var (_, report, blocks) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains("art:n12", w);
        Assert.Equal(11, blocks.ArtTextureNames.Count);
        Assert.True(blocks.TryIdOf("sample:n12", out var id));
        Assert.Null(blocks.Get(id).Texture);
    }

    [Fact]
    public void TwoBlocksShareOneArt_UseOneSlot()
    {
        PutPng("sample", "a");
        Put("sample", "blocks", "x.json", Block("sample:x", "art:a"));
        Put("sample", "blocks", "y.json", Block("sample:y", "art:a"));
        var (_, report, blocks) = Load();
        Assert.Empty(report.Warnings);
        Assert.Equal(new[] { "a" }, blocks.ArtTextureNames);
        Assert.Equal("art:a", blocks.Get(blocks.IdOf("sample:x")).Texture);
        Assert.Equal("art:a", blocks.Get(blocks.IdOf("sample:y")).Texture);
    }

    [Fact]
    public void PatternTextures_Unchanged()
    {
        Put("sample", "blocks", "g.json", Block("sample:g", "grain"));
        Put("sample", "blocks", "b.json", Block("sample:b", "bogus"));
        var (_, report, blocks) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains("bogus", w);
        Assert.Equal("grain", blocks.Get(blocks.IdOf("sample:g")).Texture);
        Assert.True(blocks.TryIdOf("sample:b", out var id));
        Assert.Null(blocks.Get(id).Texture);
    }

    [Fact]
    public void SameArtNameInTwoMods_WarnsOnceAndKeepsFirstMod()
    {
        PutPng("a", "stone2");
        PutPng("b", "stone2");
        Put("c", "blocks", "x.json", Block("c:x", "art:stone2"));
        Put("c", "blocks", "y.json", Block("c:y", "art:stone2"));
        var (loader, report, blocks) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains("'a'", w);
        Assert.Contains("'b'", w);
        Assert.Contains("stone2", w);
        Assert.Equal("art:stone2", blocks.Get(blocks.IdOf("c:x")).Texture);
        Assert.Equal(Path.Combine(_root, "a", "textures", "stone2.png"), loader.ArtTexturePaths["stone2"]);
    }

    [Fact]
    public void BlockJson_KeepsArtTextureString()
    {
        var def = BlockJson.Parse("""{ "id": "sample:a", "opaque": true, "color": [1, 2, 3], "texture": "art:stone2" }""", out var error);
        Assert.Equal("", error ?? "");
        Assert.NotNull(def);
        Assert.Equal("art:stone2", def!.Texture);
    }
}
