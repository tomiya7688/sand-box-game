using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 拡張子 .json の大文字小文字を区別しないことを確かめる（Linux は大文字小文字を区別するファイルシステム）。
public class ModLoaderExtensionCaseTests : IDisposable
{
    private const string Stone = """{ "id": "base:stone", "opaque": true, "color": [128, 128, 128] }""";
    private const string Hut = """{"format":1,"size":[1,1,1],"palette":["base:stone"],"cells":[{"p":[0,0,0],"b":0}]}""";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "modext_" + Guid.NewGuid().ToString("N"));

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
    public void LoadMods_UpperCaseJsonExtension_IsLoaded()
    {
        Put("sample", "blocks", "stone.json", Stone);
        Put("sample", "structures", "hut.JSON", Hut);
        var (loader, report) = Load();
        Assert.Empty(report.Warnings);
        Assert.Equal("sample:hut", Assert.Single(loader.Structures.Entries).Id);
    }
}
