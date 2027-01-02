using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class WorldInfoTests
{
    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid() + ".json");

    [Fact]
    public void WorldInfo_RoundTrip()
    {
        var path = TempPath();
        try
        {
            WorldInfoStore.Save(path, new WorldInfo(42, 1, 2, 3, 100));
            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            Assert.Equal(new WorldInfo(42, 1, 2, 3, 100), loaded.Info);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void WorldInfo_BrokenJson_IsUnreadable_AndContentIsKeptInBackup()
    {
        var path = TempPath();
        string? backup = null;
        try
        {
            File.WriteAllText(path, "{ broken");
            var r = WorldInfoStore.Load(path);
            backup = r.BackupPath;
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.Null(r.Info);
            Assert.NotNull(backup);
            Assert.Equal("{ broken", File.ReadAllText(backup!));
        }
        finally
        {
            File.Delete(path);
            if (backup != null) File.Delete(backup);
        }
    }

    [Fact]
    public void WorldInfo_LowerCaseKeys_IsUnreadable_NotOk()
    {
        // Deserialize は大文字小文字を区別するので、小文字のキーは欠損として扱う（Seed=0 で読まない）
        var path = TempPath();
        string? backup = null;
        try
        {
            File.WriteAllText(path, "{\"seed\":42,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0}");
            var r = WorldInfoStore.Load(path);
            backup = r.BackupPath;
            Assert.NotEqual(WorldInfoLoadStatus.Ok, r.Status);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.Null(r.Info);
        }
        finally
        {
            File.Delete(path);
            if (backup != null) File.Delete(backup);
        }
    }

    [Fact]
    public void WorldInfo_SaveNaNPlayerX_DoesNotThrow_AndKeepsExistingFile()
    {
        var path = TempPath();
        try
        {
            WorldInfoStore.Save(path, new WorldInfo(42, 1, 2, 3, 100));
            var before = File.ReadAllBytes(path);

            WorldInfoSaveResult? result = null;
            var ex = Record.Exception(() => { result = WorldInfoStore.Save(path, new WorldInfo(42, double.NaN, 2, 3, 100)); });

            Assert.Null(ex);
            Assert.NotNull(result);
            Assert.False(result!.Ok);
            Assert.False(string.IsNullOrEmpty(result.Error));
            Assert.Equal(before, File.ReadAllBytes(path));
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("2.0", 2L)]
    [InlineData("1e3", 1000L)]
    public void WorldInfo_IntegralDecimalOrExponentTickCount_IsNormalized(string tickJson, long expected)
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, "{\"Seed\":42,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":" + tickJson + "}");
            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, r.Status);
            Assert.Equal(expected, r.Info!.TickCount);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void WorldInfo_NonIntegralTickCount_IsUnreadable_NotRounded()
    {
        var path = TempPath();
        string? backup = null;
        try
        {
            File.WriteAllText(path, "{\"Seed\":42,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":2.5}");
            var r = WorldInfoStore.Load(path);
            backup = r.BackupPath;
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.Null(r.Info);
        }
        finally
        {
            File.Delete(path);
            if (backup != null) File.Delete(backup);
        }
    }

    [Fact]
    public void WorldInfo_NegativeTickCount_IsUnreadable()
    {
        var path = TempPath();
        string? backup = null;
        try
        {
            File.WriteAllText(path, "{\"Seed\":42,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":-1}");
            var r = WorldInfoStore.Load(path);
            backup = r.BackupPath;
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.Null(r.Info);
        }
        finally
        {
            File.Delete(path);
            if (backup != null) File.Delete(backup);
        }
    }

    [Fact]
    public void WorldInfo_ExtremeCoordinate_IsUnreadable()
    {
        var path = TempPath();
        string? backup = null;
        try
        {
            File.WriteAllText(path, "{\"Seed\":42,\"PlayerX\":30000001,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0}");
            var r = WorldInfoStore.Load(path);
            backup = r.BackupPath;
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.Null(r.Info);
        }
        finally
        {
            File.Delete(path);
            if (backup != null) File.Delete(backup);
        }
    }

    // Issue #90: 読み込みの上限検査は X だけでなく Y / Z の両方にも効く（以前は X しか試験が無かった）
    [Theory]
    [InlineData(30000001, 0, 0)]
    [InlineData(-30000001, 0, 0)]
    [InlineData(0, 30000001, 0)]
    [InlineData(0, -30000001, 0)]
    [InlineData(0, 0, 30000001)]
    [InlineData(0, 0, -30000001)]
    public void WorldInfo_LoadExtremeCoordinate_OnAnyAxis_IsUnreadable(int x, int y, int z)
    {
        var path = TempPath();
        string? backup = null;
        try
        {
            File.WriteAllText(path, $"{{\"Seed\":42,\"PlayerX\":{x},\"PlayerY\":{y},\"PlayerZ\":{z},\"TickCount\":0}}");
            var r = WorldInfoStore.Load(path);
            backup = r.BackupPath;
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.Null(r.Info);
        }
        finally
        {
            File.Delete(path);
            if (backup != null) File.Delete(backup);
        }
    }

    [Theory]
    [InlineData(30000001, 0, 0)]
    [InlineData(-30000001, 0, 0)]
    [InlineData(0, 30000001, 0)]
    [InlineData(0, 0, -30000001)]
    public void WorldInfo_SaveExtremeCoordinate_IsRejected_AndWritesNothing(double x, double y, double z)
    {
        var path = TempPath();
        try
        {
            var result = WorldInfoStore.Save(path, new WorldInfo(42, x, y, z, 100));
            Assert.False(result.Ok);
            Assert.False(string.IsNullOrEmpty(result.Error));
            Assert.False(File.Exists(path));
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void WorldInfo_SaveNegativeTickCount_IsRejected_AndKeepsExistingFile()
    {
        var path = TempPath();
        try
        {
            WorldInfoStore.Save(path, new WorldInfo(42, 1, 2, 3, 100));
            var before = File.ReadAllBytes(path);

            var result = WorldInfoStore.Save(path, new WorldInfo(42, 1, 2, 3, -1));
            Assert.False(result.Ok);
            Assert.False(string.IsNullOrEmpty(result.Error));
            Assert.Equal(before, File.ReadAllBytes(path));
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void WorldInfo_SaveBoundaryValues_AreAccepted_AndRoundTrip()
    {
        // 境界（|座標| = 30000000、TickCount = 0）は読み込みと同じく許容されるので、保存も通る
        var path = TempPath();
        try
        {
            var info = new WorldInfo(42, 30000000, -30000000, 0, 0);
            Assert.True(WorldInfoStore.Save(path, info).Ok);
            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            Assert.Equal(info, loaded.Info);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void WorldInfo_MissingFile_ReturnsMissing()
    {
        var r = WorldInfoStore.Load(TempPath());
        Assert.Equal(WorldInfoLoadStatus.Missing, r.Status);
        Assert.Null(r.Info);
    }

    [Fact]
    public void WorldInfo_MissingFile_WarnsOnce()
    {
        var r = WorldInfoStore.Load(TempPath());
        Assert.Equal(WorldInfoLoadStatus.Missing, r.Status);
        Assert.Single(r.Warnings);
        Assert.Contains("world.json", r.Warnings[0]);
    }

    [Fact]
    public void SaveDirtyChunks_ClearsFlagOnlyOnSuccess()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid());
        try
        {
            var reg = new BlockRegistry();
            reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
            reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
            reg.Register(new BlockDefinition("base:grass", true, new Color32(60, 170, 60)));
            var world = new World(reg);
            // R37: 新規チャンクは既定で SaveDirty=false なので、編集済みとして明示的に立てる
            var bad = new Chunk(new ChunkPos(0, 0)) { SaveDirty = true };
            var good = new Chunk(new ChunkPos(1, 0)) { SaveDirty = true };
            world.AddChunk(bad);
            world.AddChunk(good);
            var manager = new ChunkManager(world, new FlatTerrainGenerator(reg, 8, FlatTestNames.Base), 1);

            // chunk_0_0 の保存だけ失敗させる
            var save = new WorldSaveService(dir, s =>
            {
                if (((FileStream)s).Name.Contains("chunk_0_0")) throw new IOException("injected");
            });

            var failed = manager.SaveDirtyChunks(save, reg);

            Assert.Equal(new[] { new ChunkPos(0, 0) }, failed);
            Assert.True(bad.SaveDirty);
            Assert.False(good.SaveDirty);
            Assert.True(File.Exists(Path.Combine(dir, "chunk_1_0.sbch")));
            Assert.False(File.Exists(Path.Combine(dir, "chunk_0_0.sbch")));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void SaveDirtyChunks_RespectsMaxChunks()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid());
        try
        {
            var reg = new BlockRegistry();
            reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
            reg.Register(new BlockDefinition("base:dirt", true, new Color32(134, 96, 67)));
            reg.Register(new BlockDefinition("base:grass", true, new Color32(60, 170, 60)));
            var world = new World(reg);
            // R37: 新規チャンクは既定で SaveDirty=false なので、編集済みとして明示的に立てる
            for (int i = 0; i < 3; i++) world.AddChunk(new Chunk(new ChunkPos(i, 0)) { SaveDirty = true });
            var manager = new ChunkManager(world, new FlatTerrainGenerator(reg, 8, FlatTestNames.Base), 1);

            var failed = manager.SaveDirtyChunks(new WorldSaveService(dir), reg, maxChunks: 2);

            Assert.Empty(failed);
            Assert.Equal(1, world.LoadedChunks.Count(c => c.SaveDirty));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void WorldInfo_HealthyFileWithIOExceptionOnRead_IsNotMovedAside()
    {
        // 読み込みの一時的な IOException（別プロセスのロック・権限相当）。健全なファイルは退避せず、後で読めれば Ok になること
        var path = TempPath();
        var dir = Path.GetDirectoryName(path)!;
        try
        {
            WorldInfoStore.Save(path, new WorldInfo(42, 1, 2, 3, 100));
            var before = File.ReadAllBytes(path);

            // 読み込みだけ IOException にする。旧コードが退避を試みたときは、両 OS で名前変更が成功するように共有モードを選ぶ。
            // Linux: 排他ロックで読み込みを失敗させる（名前変更は妨げられない）。
            // Windows: 排他ロックだと名前変更も失敗して退避が起きないため、読み込み共有を外し、削除共有だけ許す。
            var holdShare = OperatingSystem.IsWindows() ? FileShare.Write | FileShare.Delete : FileShare.None;
            using (new FileStream(path, FileMode.Open, FileAccess.Read, holdShare))
            {
                var r = WorldInfoStore.Load(path);
                Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
                Assert.Null(r.BackupPath);
            }

            // 健全なファイルは元の場所に残り、退避先も作られない
            Assert.True(File.Exists(path));
            Assert.Equal(before, File.ReadAllBytes(path));
            Assert.Empty(Directory.GetFiles(dir, Path.GetFileName(path) + ".corrupt-*"));

            // ロックが外れたら読める
            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            Assert.Equal(new WorldInfo(42, 1, 2, 3, 100), loaded.Info);
        }
        finally
        {
            File.Delete(path);
            foreach (var f in Directory.GetFiles(dir, Path.GetFileName(path) + ".corrupt-*")) File.Delete(f);
        }
    }
}
