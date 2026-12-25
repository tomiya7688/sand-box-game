using System.Text.Json;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #442: 保存時に Inventory / GeneratorFingerprint が null で渡されても、既存の world.json の値を消さない。
public class Issue442KeepNullFieldsTests
{
    private const string Known = "\"Seed\":5,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0";

    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid() + ".json");

    [Fact]
    public void Save_WithNullInventory_KeepsExistingInventory()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, "{" + Known + ",\"Inventory\":{\"stone\":3}}");

            Assert.True(WorldInfoStore.Save(path, new WorldInfo(5, 1, 2, 3, 10)).Ok);

            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            Assert.Equal("{\"stone\":3}", doc.RootElement.GetProperty("Inventory").GetRawText());
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Save_WithNullGeneratorFingerprint_KeepsExistingFingerprint()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, "{" + Known + ",\"GeneratorFingerprint\":\"0123456789abcdef\"}");

            Assert.True(WorldInfoStore.Save(path, new WorldInfo(5, 1, 2, 3, 10)).Ok);

            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            Assert.Equal("0123456789abcdef", doc.RootElement.GetProperty("GeneratorFingerprint").GetString());
        }
        finally { File.Delete(path); }
    }
}
