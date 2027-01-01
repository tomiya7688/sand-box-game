using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #112: mods/<mod>/structures のサブフォルダの中の JSON は読まれず、警告も出ず、構造物が消えて見えていた。
// 方針: サブフォルダは読まず（ID の作り方を決めない）、JSON を含むサブフォルダごとに警告を出す。
public class Issue112SubfolderStructureWarningTests : IDisposable
{
    private const string Stone = """{ "id": "base:stone", "opaque": true, "color": [128, 128, 128] }""";
    private const string Hut = """{"format":1,"size":[1,1,1],"palette":["base:stone"],"cells":[{"p":[0,0,0],"b":0}]}""";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "issue112_" + Guid.NewGuid().ToString("N"));

    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    private void Put(string mod, string sub, string file, string text)
    {
        var dir = Path.Combine(_root, mod, sub);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, file), text);
    }

    private (ModLoader Loader, LoadReport Report) Load()
    {
        var report = new LoadReport();
        var loader = new ModLoader(new BlockRegistry(), new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry(), new StructureLibrary());
        loader.LoadMods(_root);
        return (loader, report);
    }

    [Fact]
    public void LoadMods_JsonInSubfolder_WarnsAndIsNotLoaded()
    {
        Put("base", "blocks", "stone.json", Stone);
        Put("sample", "structures/sub", "hut.json", Hut);

        var (loader, report) = Load();

        Assert.Empty(loader.Structures.Entries);
        var warning = Assert.Single(report.Warnings);
        Assert.Contains(Path.Combine("structures", "sub"), warning);
        Assert.Contains("サブフォルダ", warning);
    }

    [Fact]
    public void LoadMods_SubfolderWithoutJson_DoesNotWarn()
    {
        Put("base", "blocks", "stone.json", Stone);
        Directory.CreateDirectory(Path.Combine(_root, "sample", "structures", "empty"));

        var (_, report) = Load();

        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void LoadMods_TopLevelStructureStillLoads_AlongsideSubfolder()
    {
        Put("base", "blocks", "stone.json", Stone);
        Put("sample", "structures", "top.json", Hut);
        Put("sample", "structures/sub", "hut.json", Hut);

        var (loader, report) = Load();

        Assert.Equal("sample:top", Assert.Single(loader.Structures.Entries).Id);
        Assert.Single(report.Warnings);
    }
}
