using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class EntityLoadTests : IDisposable
{
    private const string Valid = """{ "id": "sample:slime", "health": 10, "speed": 1.5 }""";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "modentity_" + Guid.NewGuid().ToString("N"));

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
    public void LoadMods_ValidEntity_LoadsWithoutWarning()
    {
        Put("sample", "entities", "slime.json", Valid);
        var (loader, report) = Load();
        Assert.Empty(report.Warnings);
        var def = Assert.Single(loader.Entities.All);
        Assert.Equal("sample:slime", def.Id);
        Assert.Equal(10, def.Health);
        Assert.Equal(1.5, def.Speed);
        Assert.Null(def.Spawn);
        Assert.Null(def.Behavior);
    }

    [Fact]
    public void LoadMods_MissingHealth_WarnsAndSkips()
    {
        Put("sample", "entities", "slime.json", """{ "id": "sample:slime", "speed": 1.5 }""");
        var (loader, report) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains("health", w);
        Assert.Empty(loader.Entities.All);
    }

    [Fact]
    public void LoadMods_LightMaxSixteen_WarnsAndSkips()
    {
        Put("sample", "entities", "slime.json", """
            { "id": "sample:slime", "health": 10, "speed": 1.5,
              "spawn": { "on": "base:grass", "light": { "min": 0, "max": 16 }, "limit": 4 } }
            """);
        var (loader, report) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains("light", w);
        Assert.Empty(loader.Entities.All);
    }

    [Fact]
    public void LoadMods_MissingId_WarnsAndSkips()
    {
        Put("sample", "entities", "slime.json", """{ "health": 10, "speed": 1.5 }""");
        var (loader, report) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains("id", w);
        Assert.Empty(loader.Entities.All);
    }

    [Fact]
    public void LoadMods_BehaviorNotDefined_WarnsAndLoadsWithoutBehavior()
    {
        Put("sample", "entities", "slime.json", """{ "id": "sample:slime", "health": 10, "speed": 1.5, "behavior": "sample:nope" }""");
        var (loader, report) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains("behavior", w);
        Assert.Contains("sample:nope", w);
        var def = Assert.Single(loader.Entities.All);
        Assert.Null(def.Behavior);
    }

    [Fact]
    public void LoadMods_MissingSpeed_WarnsAndSkips()
    {
        Put("sample", "entities", "slime.json", """{ "id": "sample:slime", "health": 10 }""");
        var (loader, report) = Load();
        var w = Assert.Single(report.Warnings);
        Assert.Contains("speed", w);
        Assert.Empty(loader.Entities.All);
    }
}
