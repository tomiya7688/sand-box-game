using SandBox.Core;
using Xunit;

namespace Core.Tests;

// world.json の任意項目 GeneratorFingerprint（設計 §5.2）。無いファイルも従来どおり読める。
public class WorldInfoFingerprintTests
{
    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbfp_" + Guid.NewGuid() + ".json");

    [Fact]
    public void Fingerprint_RoundTrips()
    {
        var path = TempPath();
        try
        {
            var info = new WorldInfo(42, 1, 2, 3, 100, "terrain-1", null, "0123456789abcdef");
            Assert.True(WorldInfoStore.Save(path, info).Ok);
            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            Assert.Equal("0123456789abcdef", loaded.Info!.GeneratorFingerprint);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Fingerprint_OmittedWhenNull()
    {
        var path = TempPath();
        try
        {
            WorldInfoStore.Save(path, new WorldInfo(42, 1, 2, 3, 100));
            Assert.DoesNotContain("GeneratorFingerprint", File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void OldFileWithoutFingerprint_LoadsAsNull()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, """{"Seed":42,"PlayerX":1,"PlayerY":2,"PlayerZ":3,"TickCount":100}""");
            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            Assert.Null(loaded.Info!.GeneratorFingerprint);
        }
        finally { File.Delete(path); }
    }
}
