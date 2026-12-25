using System.Text.Json;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #405: world.json の未知のキーは、保存で消さずに残す。
public class WorldInfoUnknownKeysTests
{
    private const string Known = "\"Seed\":5,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0";

    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid() + ".json");

    [Fact]
    public void Save_AfterLoad_KeepsUnknownKeys()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, "{" + Known + ",\"Version\":2,\"Notes\":\"keep me\",\"Extra\":{\"a\":[1,\"\\uD800\"]}}");
            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, r.Status);

            // Main と同じく、読んだ Info を使わず作り直した値で保存する。2 回保存しても残る
            Assert.True(WorldInfoStore.Save(path, new WorldInfo(5, 1, 2, 3, 10)).Ok);
            Assert.True(WorldInfoStore.Save(path, new WorldInfo(5, 4, 2, 3, 20)).Ok);

            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            Assert.Equal(2, root.GetProperty("Version").GetInt32());
            Assert.Equal("keep me", root.GetProperty("Notes").GetString());
            Assert.Equal("{\"a\":[1,\"\\uD800\"]}", root.GetProperty("Extra").GetRawText());
            Assert.Equal(20, root.GetProperty("TickCount").GetInt64());
            Assert.Equal(4, root.GetProperty("PlayerX").GetDouble());
        }
        finally { File.Delete(path); }
    }

    // 残せない場合は、消して書かずに理由を返して保存しない
    [Theory]
    [InlineData("{" + Known + ",\"\\uD800\":1}")]
    [InlineData("{\"Seed\":5,")]
    [InlineData("[1]")]
    public void Save_WhenUnknownKeysCannotBeKept_IsRefusedAndFileUnchanged(string original)
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, original);
            var saved = WorldInfoStore.Save(path, new WorldInfo(5, 1, 2, 3, 10));

            Assert.False(saved.Ok);
            Assert.Contains("world.json を保存しない", saved.Error);
            Assert.Equal(original, File.ReadAllText(path));
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally { File.Delete(path); }
    }
}
