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
    public void PartialSpawn_SpawnXOnly_IsUnreadable()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, """{"Seed":42,"PlayerX":1,"PlayerY":2,"PlayerZ":3,"TickCount":100,"SpawnX":5}""");
            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, loaded.Status);
            Assert.Contains("SpawnZ", loaded.Error!);
        }
        finally { CleanUp(path); }
    }

    // #481: SpawnX のみ、または SpawnX と SpawnY だけ書かれているのは黙って無視せず、原因を示して拒否する
    [Fact]
    public void PartialSpawn_NullValueCountsAsMissing_IsUnreadable()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, """{"Seed":42,"PlayerX":1,"PlayerY":2,"PlayerZ":3,"TickCount":100,"SpawnX":null,"SpawnY":6,"SpawnZ":7}""");
            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, loaded.Status);
        }
        finally { CleanUp(path); }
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

    // #481: SpawnX/Y のみで SpawnZ が無い場合は、黙って無視せず読めないものとして拒否する
    [Fact]
    public void SpawnMissingZ_IsUnreadable()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, """{"Seed":42,"PlayerX":1,"PlayerY":2,"PlayerZ":3,"TickCount":100,"SpawnX":5,"SpawnY":6}""");
            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, loaded.Status);
            Assert.Contains("SpawnZ", loaded.Error!);
        }
        finally { CleanUp(path); }
    }

    // 境界（#481）: ±30000000 は範囲内。読めて Spawn が設定される
    [Theory]
    [InlineData(30000000)]
    [InlineData(-30000000)]
    public void SpawnAtRangeLimit_LoadsOk(int value)
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, $$"""{"Seed":42,"PlayerX":1,"PlayerY":2,"PlayerZ":3,"TickCount":100,"SpawnX":{{value}},"SpawnY":{{value}},"SpawnZ":{{value}}}""");
            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            Assert.NotNull(loaded.Info!.Spawn);
            Assert.Equal(new WorldPos(value, value, value), loaded.Info!.Spawn);
        }
        finally { CleanUp(path); }
    }

    // 境界（#481）: 30000001 は範囲外。現在の動きは Unreadable（読めない扱い）
    [Fact]
    public void SpawnJustOverRangeLimit_IsUnreadableOnLoad()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, """{"Seed":42,"PlayerX":1,"PlayerY":2,"PlayerZ":3,"TickCount":100,"SpawnX":30000001,"SpawnY":30000001,"SpawnZ":30000001}""");
            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, loaded.Status);
        }
        finally { CleanUp(path); }
    }

    // 境界（#481）: 空ファイルは壊れた内容として扱われ、world.json.corrupt-* へ退避される
    [Fact]
    public void EmptyFile_IsUnreadableAndMovedToCorrupt()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, "");
            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, loaded.Status);
            Assert.NotNull(loaded.BackupPath);
            Assert.Contains(".corrupt-", loaded.BackupPath!);
            Assert.True(File.Exists(loaded.BackupPath!));
            Assert.False(File.Exists(path));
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
