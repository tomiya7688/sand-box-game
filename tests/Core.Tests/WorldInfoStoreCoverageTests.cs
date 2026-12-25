using SandBox.Core;
using Xunit;

namespace Core.Tests;

// WorldInfoStore の未カバー分岐（Inventory の個数、Seed の指数表記・範囲外、既存ファイルが配列・壊れたJSON、0 バイトの world.json）。
// 各テストの前に、コードの現在の動作をコメントに書く。
public class WorldInfoStoreCoverageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbtest_wis_cov_" + Guid.NewGuid());
    private static readonly DateTime FixedNow = new(2024, 1, 2, 3, 4, 5);

    public WorldInfoStoreCoverageTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private string WorldPath => Path.Combine(_dir, "world.json");

    // Save: 現在の動作（WorldInfoStore.cs:348-351）は FindInvalidValue で Inventory の個数が 1 未満なら
    // 例外を投げず、WorldInfoSaveResult(false, "範囲外の値のため…") を返し、ファイルには触れない。
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Save_NegativeOrZeroInventoryCount_FailsWithoutWriting(int count)
    {
        var info = new WorldInfo(1, 0, 0, 0, 0,
            Inventory: new Dictionary<string, int> { ["stone"] = count });

        var r = WorldInfoStore.Save(WorldPath, info);

        Assert.False(r.Ok);
        Assert.Contains("範囲外の値", r.Error);
        Assert.Contains("Inventory の個数が 1 未満", r.Error);
        Assert.False(File.Exists(WorldPath));
        Assert.False(File.Exists(WorldPath + ".tmp"));
    }

    // Load: 現在の動作（WorldInfoStore.cs:273-284, 304）は FindInvalidValue が返したら、
    // 元のファイルを world.json.corrupt-yyyyMMddHHmmss へ退避し、Unreadable を返す。Inventory の値は読まない。
    [Fact]
    public void Load_NegativeInventoryCount_IsUnreadableAndMovedToCorruptBackup()
    {
        const string content = "{\"Seed\":1,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0,\"Inventory\":{\"stone\":-1}}";
        File.WriteAllText(WorldPath, content);

        var r = WorldInfoStore.Load(WorldPath, FixedNow);

        Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
        Assert.Null(r.Info);
        Assert.Contains("Inventory の個数が 1 未満", r.Error);
        Assert.False(r.MayWriteWorldInfo);
        Assert.False(File.Exists(WorldPath));
        Assert.Equal(Path.Combine(_dir, "world.json.corrupt-20240102030405"), r.BackupPath);
        Assert.Equal(content, File.ReadAllText(r.BackupPath!));
    }

    // Load: 現在の動作（WorldInfoStore.cs:366-375, 378-382, 403-422）は Seed の "1e+3" を
    // 指数部の符号 "+" を含めて読み、整数値 1000 として long に正規化する。元のファイルは書き換えない。
    [Fact]
    public void Load_SeedWithExponentPlusSign_LoadsAsIntegerValue_AndFileIsNotRewritten()
    {
        const string original = "{\"Seed\":1e+3,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0}";
        File.WriteAllText(WorldPath, original);

        var r = WorldInfoStore.Load(WorldPath, FixedNow);

        Assert.Equal(WorldInfoLoadStatus.Ok, r.Status);
        Assert.NotNull(r.Info);
        Assert.Equal(1000L, r.Info!.Seed);
        Assert.Equal(original, File.ReadAllText(WorldPath));
    }

    // Load: 現在の動作（WorldInfoStore.cs:419）は桁数 + 指数が 19 を超える Seed（1e19 は 20 桁）を
    // TryParseExactLong が false にし、seedError を返す。Load は退避せず、元のファイルを残して Unreadable を返す。
    [Fact]
    public void Load_SeedOutOfLongRange_IsUnreadable_AndFileIsKeptInPlace()
    {
        const string original = "{\"Seed\":1e19,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0}";
        File.WriteAllText(WorldPath, original);

        var r = WorldInfoStore.Load(WorldPath, FixedNow);

        Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
        Assert.Null(r.Info);
        Assert.Null(r.BackupPath);
        Assert.Contains("範囲外", r.Error);
        Assert.False(r.MayWriteWorldInfo);
        Assert.Equal(original, File.ReadAllText(WorldPath));
        Assert.Empty(Directory.EnumerateFiles(_dir, "world.json.corrupt-*"));
    }

    // Save: 現在の動作（WorldInfoStore.cs:112-113, 136）は既存の world.json が JSON 配列のとき、
    // KeepUnknownKeys が null を返し、Save は書かずに WorldInfoSaveResult(false, "既存のファイルの未知のキーを残せない…") を返す。
    [Fact]
    public void Save_ExistingWorldJsonIsArray_FailsAndLeavesFileUnchanged()
    {
        const string existing = "[1,2,3]";
        File.WriteAllText(WorldPath, existing);

        var r = WorldInfoStore.Save(WorldPath, new WorldInfo(5, 1, 2, 3, 10));

        Assert.False(r.Ok);
        Assert.Contains("既存のファイルの未知のキーを残せない", r.Error);
        Assert.Equal(existing, File.ReadAllText(WorldPath));
        Assert.False(File.Exists(WorldPath + ".tmp"));
    }

    // Save: 現在の動作（WorldInfoStore.cs:112 の JsonDocument.Parse が JsonException を投げ、
    // KeepUnknownKeys の catch（136）が null を返す）。Save は書かずに失敗を返し、元のファイルを残す。
    [Fact]
    public void Save_ExistingWorldJsonIsBrokenJson_FailsAndLeavesFileUnchanged()
    {
        const string existing = "{\"Seed\":";
        File.WriteAllText(WorldPath, existing);

        var r = WorldInfoStore.Save(WorldPath, new WorldInfo(5, 1, 2, 3, 10));

        Assert.False(r.Ok);
        Assert.Contains("既存のファイルの未知のキーを残せない", r.Error);
        Assert.Equal(existing, File.ReadAllText(WorldPath));
        Assert.False(File.Exists(WorldPath + ".tmp"));
    }

    // Load: 現在の動作（WorldInfoStore.cs:236-243 の ReadAllText が "" を返し、FindDuplicateKey の
    // JsonDocument.Parse が JsonException を投げ、catch（293）が error に入れる）。
    // 元のファイルは world.json.corrupt-… へ退避され、Unreadable になる。中身は空のまま退避先に残る。
    [Fact]
    public void Load_ZeroByteWorldJson_IsUnreadable_AndMovedToCorruptBackupKeepingEmptyContent()
    {
        File.WriteAllBytes(WorldPath, Array.Empty<byte>());

        var r = WorldInfoStore.Load(WorldPath, FixedNow);

        Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
        Assert.Null(r.Info);
        Assert.NotNull(r.Error);
        Assert.False(r.MayWriteWorldInfo);
        Assert.False(File.Exists(WorldPath));
        Assert.Equal(Path.Combine(_dir, "world.json.corrupt-20240102030405"), r.BackupPath);
        Assert.Empty(File.ReadAllBytes(r.BackupPath!));
    }
}
