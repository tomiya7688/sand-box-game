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
            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.Null(r.Info);
            Assert.NotNull(r.Error);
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
            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.Null(r.Info);
            Assert.NotNull(r.Error);
        }
        finally { File.Delete(path); }
    }

    // Issue #413: 読めない扱いにするとき、world.json は 1 バイトも変えないこと（書き直しを試みても元のファイルに触れない）。
    // 理由の文言は、書けた名前（Seed / TickCount）を含むこと。
    [Theory]
    [InlineData("""{"Seed":1e3,"PlayerX":0,"PlayerY":0,"PlayerZ":0,"TickCount":0,"Generator":"\ud800"}""", "Seed")]
    [InlineData("""{"Seed":1,"PlayerX":0,"PlayerY":0,"PlayerZ":0,"TickCount":2.0,"Generator":"\ud800"}""", "TickCount")]
    public void WorldInfoExceptionShape_RewriteFailure_LeavesFileUntouched_AndNamesField(string original, string field)
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, original);
            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.NotNull(r.Error);
            Assert.Contains(field, r.Error);
            Assert.Equal(original, File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }
}
