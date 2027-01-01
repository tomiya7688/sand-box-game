using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #265: 構造物の .json にファイルサイズの上限が無く、パレットの件数にも上限が無かった。
public class Issue265StructureLimitsTests : IDisposable
{
    private const string Stone = """{ "id": "base:stone", "opaque": true, "color": [128, 128, 128] }""";
    private const string Hut = """{"format":1,"size":[1,1,1],"palette":["base:stone"],"cells":[{"p":[0,0,0],"b":0}]}""";
    // 上限（MaxFileBytes）を確実に超える、末尾の空白。JSON としては正しい。
    private static readonly string Oversized = Hut + new string(' ', (int)StructureLimits.MaxFileBytes + 1);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "issue265_" + Guid.NewGuid().ToString("N"));

    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    [Fact]
    public void Parse_PaletteOverCellLimit_IsCorrupt()
    {
        var (blocks, _, _) = StructureTestKit.LoadRealMods();
        var names = Enumerable.Range(0, StructureLimits.MaxCells + 1).Select(i => $"\"base:p{i}\"");
        var json = $"{{\"format\":1,\"size\":[1,1,1],\"palette\":[{string.Join(",", names)}],\"cells\":[{{\"p\":[0,0,0],\"b\":0}}]}}";

        var r = StructureTemplateJson.Parse(json, blocks);

        Assert.Equal(StructureParseKind.Corrupt, r.Kind);
        Assert.Contains("パレット", r.Error);
    }

    [Fact]
    public void ModLoader_OversizedStructureFile_WarnsAndIsNotRead()
    {
        Put("base", "blocks", "stone.json", Stone);
        Put("sample", "structures", "big.json", Oversized);
        var report = new LoadReport();
        var loader = new ModLoader(new BlockRegistry(), new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry(), new StructureLibrary());

        loader.LoadMods(_root);

        Assert.Empty(loader.Structures.Entries);
        Assert.Contains(report.Warnings, w => w.Contains("大きすぎ"));
    }

    [Fact]
    public void StructureStore_OversizedFile_WarnsAndKeepsFile()
    {
        var dir = StructureTestKit.NewTempDir();
        try
        {
            var path = Path.Combine(dir, "big.json");
            File.WriteAllText(path, Oversized);
            var reg = new BlockRegistry();
            reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
            var report = new LoadReport();

            var entries = new StructureStore(dir).LoadAll(reg, report);

            Assert.Empty(entries);
            Assert.Contains(report.Warnings, w => w.Contains("大きすぎ"));
            Assert.True(File.Exists(path), "読まなかったファイルは移さず残す");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch (IOException) { }
        }
    }

    private void Put(string mod, string sub, string file, string text)
    {
        var dir = Path.Combine(_root, mod, sub);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, file), text);
    }
}
