using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class ModLoaderStructureTests : IDisposable
{
    private const string Stone = """{ "id": "base:stone", "opaque": true, "color": [128, 128, 128] }""";
    private const string Hut = """{"format":1,"size":[1,1,1],"palette":["base:stone"],"cells":[{"p":[0,0,0],"b":0}]}""";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "modstruct_" + Guid.NewGuid().ToString("N"));

    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    private string Put(string mod, string sub, string file, string text)
    {
        var dir = Path.Combine(_root, mod, sub);
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, file);
        File.WriteAllText(path, text);
        return path;
    }

    private (ModLoader Loader, LoadReport Report) Load()
    {
        var report = new LoadReport();
        var loader = new ModLoader(new BlockRegistry(), new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry(), new StructureLibrary());
        loader.LoadMods(_root);
        return (loader, report);
    }

    [Fact]
    public void LoadMods_ModWithoutStructuresFolder_LoadsAsBefore()
    {
        Put("base", "blocks", "stone.json", Stone);
        var (loader, report) = Load();
        Assert.Empty(report.Warnings);
        Assert.Empty(loader.Structures.Entries);
    }

    [Fact]
    public void LoadMods_ValidTemplate_AddsEntryWithModPrefixedId()
    {
        Put("base", "blocks", "stone.json", Stone);
        Put("sample", "structures", "hut.json", Hut);
        var (loader, report) = Load();
        Assert.Empty(report.Warnings);
        Assert.Equal("sample:hut", Assert.Single(loader.Structures.Entries).Id);
    }

    [Fact]
    public void LoadMods_TemplateInSubfolder_IsNotLoadedButWarned()
    {
        // #112: サブフォルダは読まない（ID の作り方を決めていないため）。黙って消えないよう警告する。
        Put("base", "blocks", "stone.json", Stone);
        Put("sample", Path.Combine("structures", "houses"), "hut.json", Hut);
        var (loader, report) = Load();
        Assert.Empty(loader.Structures.Entries);
        var warning = Assert.Single(report.Warnings);
        Assert.Contains("houses", warning);
        Assert.Contains("読みません", warning);
    }

    [Fact]
    public void LoadMods_EmptyName_FallsBackToFileStem()
    {
        Put("base", "blocks", "stone.json", Stone);
        Put("sample", "structures", "hut.json", Hut.Replace("\"format\":1,", "\"format\":1,\"name\":\"\","));
        var (loader, report) = Load();
        Assert.Empty(report.Warnings);
        Assert.Equal("hut", Assert.Single(loader.Structures.Entries).DisplayName);
    }

    [Fact]
    public void LoadMods_UnknownBlock_WarnsAndSkips()
    {
        Put("base", "blocks", "stone.json", Stone);
        Put("sample", "structures", "nope_house.json", Hut.Replace("base:stone", "x:missing"));
        var (loader, report) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains("不明なブロック", w);
        Assert.Contains("sample:nope_house", w);
        Assert.Empty(loader.Structures.Entries);
    }

    [Fact]
    public void LoadMods_BrokenJson_WarnsAndDoesNotMoveFile()
    {
        Put("base", "blocks", "stone.json", Stone);
        var path = Put("sample", "structures", "broken.json", "not json");
        var (loader, report) = Load();
        Assert.Single(report.Warnings);
        Assert.True(File.Exists(path));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(path)!));
        Assert.Empty(loader.Structures.Entries);
    }

    [Fact]
    public void LoadMods_BaseAirInPalette_Warns()
    {
        Put("base", "blocks", "stone.json", Stone);
        Put("sample", "structures", "air.json", Hut.Replace("base:stone", "base:air"));
        var (loader, report) = Load();
        Assert.Single(report.Warnings);
        Assert.Empty(loader.Structures.Entries);
    }

    [Fact]
    public void LoadMods_TooLarge_Warns()
    {
        Put("base", "blocks", "stone.json", Stone);
        Put("sample", "structures", "big.json", Hut.Replace("[1,1,1]", "[33,1,1]"));
        var (loader, report) = Load();
        Assert.Single(report.Warnings);
        Assert.Empty(loader.Structures.Entries);
    }

    [Fact]
    public void LoadMods_InvalidFileName_Warns()
    {
        Put("base", "blocks", "stone.json", Stone);
        Put("sample", "structures", "Bad Name.json", Hut);
        var (loader, report) = Load();
        Assert.Single(report.Warnings);
        Assert.Empty(loader.Structures.Entries);
    }

    [Theory]
    [InlineData("Bad Name")]
    [InlineData("Sample")]
    [InlineData("a.b")]
    // ハイフンは ID の名前空間（ブロック ID の規則 [a-z0-9_]）に合わないので読み飛ばす（#61）
    [InlineData("my-mod")]
    public void LoadMods_InvalidModFolderName_WarnsAndSkipsStructure(string modFolder)
    {
        Put("base", "blocks", "stone.json", Stone);
        var path = Put(modFolder, "structures", "hut.json", Hut);
        var (loader, report) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains(path, w);
        Assert.Empty(loader.Structures.Entries);
    }

    [Fact]
    public void LoadMods_TemplateMayUseBlockFromLaterMod()
    {
        Put("a", "structures", "t.json", Hut);
        Put("base", "blocks", "stone.json", Stone);
        var (loader, report) = Load();
        Assert.Empty(report.Warnings);
        Assert.Equal("a:t", Assert.Single(loader.Structures.Entries).Id);
    }

    [Fact]
    public void LoadMods_OldConstructors_ExposeEmptyStructures()
    {
        var loader = new ModLoader(new BlockRegistry(), new ItemRegistry(), new LoadReport());
        Assert.NotNull(loader.Structures);
        Assert.Empty(loader.Structures.Entries);
    }

    [Fact]
    public void LoadMods_ModEntriesAreReadOnly()
    {
        Put("base", "blocks", "stone.json", Stone);
        Put("sample", "structures", "hut.json", Hut);
        var (loader, _) = Load();
        Assert.True(Assert.Single(loader.Structures.Entries).IsReadOnly);
    }
}
