using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #406: 比べられない孤立サロゲートのキーだけを飛ばし、同じオブジェクトの他のキーと兄弟は重複を検査する。
public class SurrogateSiblingDuplicateTests
{
    private const string Required = "\"Seed\":1,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0";

    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid() + ".json");

    [Theory]
    [InlineData("\"X\":{\"\\uD800\":1,\"a\":1,\"a\":2}")]
    [InlineData("\"X\":{\"a\":1,\"\\uD800\":1,\"a\":2}")]
    [InlineData("\"\\uD800\":1,\"a\":1,\"a\":2")]
    [InlineData("\"X\":{\"\\uD800\":1},\"Y\":{\"a\":1,\"a\":2}")]
    [InlineData("\"X\":{\"\\uD800\":{\"a\":1,\"a\":2}}")]
    public void DuplicateNearLoneSurrogateKey_IsUnreadable(string extra)
    {
        var path = TempPath();
        string original = "{" + Required + "," + extra + "}";
        try
        {
            File.WriteAllText(path, original);
            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.Null(r.Info);
            Assert.Contains("キー a が重複", r.Error);
            Assert.Equal(original, File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void NestedLoneSurrogateKeyWithoutDuplicate_LoadsOk()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, "{" + Required + ",\"X\":{\"\\uD800\":1,\"a\":1}}");
            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, r.Status);
            Assert.Equal(1, r.Info!.Seed);
        }
        finally { File.Delete(path); }
    }
}
