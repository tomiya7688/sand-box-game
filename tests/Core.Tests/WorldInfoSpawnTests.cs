using SandBox.Core;
using Xunit;

namespace Core.Tests;

// world.json の任意項目 SpawnX / SpawnY / SpawnZ（リスポーン地点。2027-01-06-bed-time-design §2）。
// 無い旧ファイルも従来どおり読める（Spawn は null のまま。読む側が初期地点を使う）。
public class WorldInfoSpawnTests
{
    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbspawn_" + Guid.NewGuid() + ".json");

    [Fact]
    public void Spawn_RoundTrips()
    {
        var path = TempPath();
        try
        {
            var info = new WorldInfo(42, 1, 2, 3, 100, SpawnX: 10, SpawnY: -3, SpawnZ: 7);
            Assert.True(WorldInfoStore.Save(path, info).Ok);
            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            Assert.Equal(new WorldPos(10, -3, 7), loaded.Info!.Spawn);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Spawn_OmittedWhenNull()
    {
        var path = TempPath();
        try
        {
            WorldInfoStore.Save(path, new WorldInfo(42, 1, 2, 3, 100));
            var text = File.ReadAllText(path);
            Assert.DoesNotContain("SpawnX", text);
            Assert.DoesNotContain("SpawnY", text);
            Assert.DoesNotContain("SpawnZ", text);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void OldFileWithoutSpawn_LoadsAsNull()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, """{"Seed":42,"PlayerX":1,"PlayerY":2,"PlayerZ":3,"TickCount":100}""");
            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            Assert.Null(loaded.Info!.Spawn);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void PartialSpawn_LoadsAsNull_SoDefaultIsUsed()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, """{"Seed":42,"PlayerX":1,"PlayerY":2,"PlayerZ":3,"TickCount":100,"SpawnX":5}""");
            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            Assert.Null(loaded.Info!.Spawn);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void SpawnOutOfRange_IsRejectedOnLoad()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, """{"Seed":42,"PlayerX":1,"PlayerY":2,"PlayerZ":3,"TickCount":100,"SpawnX":40000000,"SpawnY":0,"SpawnZ":0}""");
            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, loaded.Status);
        }
        finally { CleanUp(path); }
    }

    [Fact]
    public void SpawnOutOfRange_IsRejectedOnSave()
    {
        var path = TempPath();
        try
        {
            var result = WorldInfoStore.Save(path, new WorldInfo(42, 1, 2, 3, 100, SpawnX: 0, SpawnY: -40000000, SpawnZ: 0));
            Assert.False(result.Ok);
            Assert.False(File.Exists(path));
        }
        finally { CleanUp(path); }
    }

    [Fact]
    public void SpawnNotInteger_IsRejectedOnLoad()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, """{"Seed":42,"PlayerX":1,"PlayerY":2,"PlayerZ":3,"TickCount":100,"SpawnX":1.5,"SpawnY":0,"SpawnZ":0}""");
            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, loaded.Status);
        }
        finally { CleanUp(path); }
    }

    // 退避された破損ファイル（world.json.corrupt-*）も片付ける
    private static void CleanUp(string path)
    {
        File.Delete(path);
        var dir = Path.GetDirectoryName(path)!;
        foreach (var f in Directory.EnumerateFiles(dir, Path.GetFileName(path) + ".corrupt-*")) File.Delete(f);
    }
}
