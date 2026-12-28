using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #487: 未知の模様名は、模様名とファイル名を添えて警告する。has / take / give の警告も、どのファイルから来たかを示す。
public class TexturePatternWarningTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "texpat_" + Guid.NewGuid().ToString("N"));

    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    private void Put(string mod, string sub, string file, string text)
    {
        var dir = Path.Combine(_root, mod, sub);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, file), text);
    }

    private LoadReport Load()
    {
        var report = new LoadReport();
        var loader = new ModLoader(new BlockRegistry(), new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry(), new StructureLibrary());
        loader.LoadMods(_root);
        return report;
    }

    [Fact]
    public void UnknownPattern_WarnsWithPatternNameAndFileName()
    {
        Put("sample", "blocks", "marble_block.json", """{ "id": "sample:marble", "opaque": true, "color": [1, 2, 3], "texture": "marble" }""");
        var report = Load();
        var w = Assert.Single(report.Warnings, x => x.Contains("marble"));
        Assert.Contains("marble_block.json", w);
        Assert.Contains("未知のパターン", w);
    }

    [Fact]
    public void HasTakeGiveWarning_NonClickTransition_NamesSourceFile()
    {
        Put("m", "items", "log.json", "{\"id\":\"z:log\"}");
        Put("m", "behaviors", "door_machine.json",
            "{\"id\":\"m:d\",\"initial\":\"a\",\"states\":{"
            + "\"a\":{\"transitions\":[{\"when\":{\"has\":{\"item\":\"z:log\",\"count\":1}},\"to\":\"b\"}]},"
            + "\"b\":{\"on_enter\":[{\"give\":{\"item\":\"z:log\",\"count\":1}}],\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"a\"}]}}}");
        var report = Load();
        var w = Assert.Single(report.Warnings, x => x.Contains("has / take / give"));
        Assert.Contains("door_machine.json", w);
    }
}
