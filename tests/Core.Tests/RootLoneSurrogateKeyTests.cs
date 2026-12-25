using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #433: ルート直下に孤立サロゲートのキーがあり重複が無いと、FindMissingField の InvalidOperationException が
// Load の外へ出ていた。Load は例外を投げず、読めない（Unreadable）として返し、元のファイルに触れないこと。
public class RootLoneSurrogateKeyTests
{
    private const string Required = "\"Seed\":1,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0";

    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid() + ".json");

    [Theory]
    [InlineData("\"\\uD800\":1")]
    [InlineData("\"X\":1,\"\\uD800\":1")]
    public void RootLoneSurrogateKey_ReturnsUnreadable_AndDoesNotThrow(string extra)
    {
        var path = TempPath();
        string original = "{" + Required + "," + extra + "}";
        try
        {
            File.WriteAllText(path, original);
            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.Null(r.Info);
            Assert.NotNull(r.Error);
            Assert.Equal(original, File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }
}
