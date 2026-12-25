using SandBox.Core;
using Xunit;

namespace SandBox.Core.Tests;

public class CrashPathTests
{
    [Theory]
    [InlineData("""{"x":"\ud800"}""")]
    [InlineData("""{"\udc00":1}""")]
    [InlineData("""["\ud800"]""")]
    public void Save_AfterLoadingGeneratorWithLoneSurrogate_DoesNotThrow(string generator)
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var path = Path.Combine(dir, "world.json");
            File.WriteAllText(path, "{\"Seed\":1,\"PlayerX\":0,\"PlayerY\":70,\"PlayerZ\":0,\"TickCount\":0,\"Generator\":" + generator + "}");
            var load = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, load.Status);
            var before = File.ReadAllText(path);

            var result = WorldInfoStore.Save(path, load.Info! with { TickCount = 5 });

            Assert.False(result.Ok);
            Assert.NotEmpty(result.Error);
            Assert.Equal(before, File.ReadAllText(path));
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally { Directory.Delete(dir, true); }
    }
}
