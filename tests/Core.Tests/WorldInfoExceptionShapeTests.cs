using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #407: 整数でない Seed（1e3 や TickCount 2.0 の書き直し）と、孤立サロゲートの Generator が同時にあると、
// Load が InvalidOperationException を外へ投げていた。Load は例外を投げず、読めない（Unreadable）として返すこと。
public class WorldInfoExceptionShapeTests
{
    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid() + ".json");

    [Fact]
    public void WorldInfoExceptionShape_SeedExponentWithLoneSurrogateGenerator_ReturnsUnreadable_AndDoesNotThrow()
    {
        var path = TempPath();
        string original = """{"Seed":1e3,"PlayerX":0,"PlayerY":0,"PlayerZ":0,"TickCount":0,"Generator":"\ud800"}""";
        try
        {
            File.WriteAllText(path, original);
            byte[] before = File.ReadAllBytes(path);
            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.Null(r.Info);
            Assert.NotNull(r.Error);
            Assert.Equal(before, File.ReadAllBytes(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void WorldInfoExceptionShape_TickCountDecimalWithLoneSurrogateGenerator_ReturnsUnreadable_AndDoesNotThrow()
    {
        var path = TempPath();
        string original = """{"Seed":1,"PlayerX":0,"PlayerY":0,"PlayerZ":0,"TickCount":2.0,"Generator":"\ud800"}""";
        try
        {
            File.WriteAllText(path, original);
            byte[] before = File.ReadAllBytes(path);
            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.Null(r.Info);
            Assert.NotNull(r.Error);
            Assert.Equal(before, File.ReadAllBytes(path));
        }
        finally { File.Delete(path); }
    }
}
