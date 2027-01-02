using System.Text;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// world.json の壊れた入力（空・空白のみ・配列のルート・範囲外の Seed・途中で切れた JSON・UTF-8 BOM）を
// WorldInfoStore.Load が例外を投げず、かつ黙ってデータを失わないことを確かめる。
public class WorldInfoMalformedInputTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbtest_malformed_" + Guid.NewGuid());

    public WorldInfoMalformedInputTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private string PathFor(string name = "world.json") => Path.Combine(_dir, name);

    private static byte[] Utf8NoBom(string s) => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(s);

    private const string ValidJson = "{\"Seed\":42,\"PlayerX\":1.5,\"PlayerY\":2,\"PlayerZ\":3,\"TickCount\":7}";

    // 壊れた内容は元の場所から退避され、退避先に元のバイト列がそのまま残ること（削除されないこと）を確かめる
    private void AssertMovedToBackupWithOriginalBytes(string path, byte[] original, WorldInfoLoadResult r)
    {
        Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
        Assert.Null(r.Info);
        Assert.NotNull(r.Error);
        Assert.NotNull(r.BackupPath);
        Assert.True(File.Exists(r.BackupPath!), "退避ファイルが無い（データが消えた）");
        Assert.Equal(original, File.ReadAllBytes(r.BackupPath!));
        Assert.False(File.Exists(path), "元の world.json が退避後も残っている");
    }

    [Fact]
    public void EmptyFile_IsUnreadable_AndBackedUp_WithoutThrowing()
    {
        var path = PathFor();
        var original = Array.Empty<byte>();
        File.WriteAllBytes(path, original);

        var r = WorldInfoStore.Load(path);

        AssertMovedToBackupWithOriginalBytes(path, original, r);
    }

    [Fact]
    public void WhitespaceOnlyFile_IsUnreadable_AndBackedUp_WithoutThrowing()
    {
        var path = PathFor();
        var original = Utf8NoBom(" \t\r\n  \n");
        File.WriteAllBytes(path, original);

        var r = WorldInfoStore.Load(path);

        AssertMovedToBackupWithOriginalBytes(path, original, r);
    }

    [Fact]
    public void JsonArrayAtRoot_IsUnreadable_AndBackedUp_WithoutThrowing()
    {
        var path = PathFor();
        var original = Utf8NoBom("[{\"Seed\":42,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0}]");
        File.WriteAllBytes(path, original);

        var r = WorldInfoStore.Load(path);

        AssertMovedToBackupWithOriginalBytes(path, original, r);
    }

    [Theory]
    [InlineData("-5")]
    [InlineData("-9223372036854775808")] // long.MinValue
    [InlineData("-1.0")]
    [InlineData("-2e3")]
    public void NegativeSeed_LoadsExactly(string seedLiteral)
    {
        var path = PathFor();
        File.WriteAllBytes(path, Utf8NoBom(
            "{\"Seed\":" + seedLiteral + ",\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0}"));

        var r = WorldInfoStore.Load(path);

        Assert.Equal(WorldInfoLoadStatus.Ok, r.Status);
        Assert.NotNull(r.Info);
        var expected = seedLiteral switch
        {
            "-5" => -5L,
            "-9223372036854775808" => long.MinValue,
            "-1.0" => -1L,
            "-2e3" => -2000L,
            _ => throw new InvalidOperationException(),
        };
        Assert.Equal(expected, r.Info!.Seed);
    }

    [Theory]
    [InlineData("9223372036854775808")]   // long.MaxValue + 1
    [InlineData("-9223372036854775809")]  // long.MinValue - 1
    [InlineData("1e30")]
    [InlineData("-1e30")]
    [InlineData("99999999999999999999999999")]
    public void HugeSeed_IsUnreadable_AndFileIsKeptInPlace(string seedLiteral)
    {
        var path = PathFor();
        var original = Utf8NoBom(
            "{\"Seed\":" + seedLiteral + ",\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0}");
        File.WriteAllBytes(path, original);

        // 例外を投げず、値を丸めて（黙って別の Seed にして）読まないこと
        var r = WorldInfoStore.Load(path);

        Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
        Assert.Null(r.Info);
        Assert.NotNull(r.Error);
        // 整数でない・範囲外の Seed は退避も上書きもせず、元のファイルをそのまま残す
        Assert.Null(r.BackupPath);
        Assert.True(File.Exists(path), "元の world.json が消えた（データ喪失）");
        Assert.Equal(original, File.ReadAllBytes(path));
    }

    [Fact]
    public void TruncatedJson_IsUnreadable_AndBackedUp_WithoutThrowing()
    {
        var path = PathFor();
        // ValidJson の途中で切れた内容（書き込み中の電源断などを想定）
        var original = Utf8NoBom(ValidJson.Substring(0, ValidJson.Length / 2));
        File.WriteAllBytes(path, original);

        var r = WorldInfoStore.Load(path);

        AssertMovedToBackupWithOriginalBytes(path, original, r);
    }

    [Fact]
    public void Utf8BomBeforeJson_LoadsOk_WithoutDataLoss()
    {
        var path = PathFor();
        var bom = new byte[] { 0xEF, 0xBB, 0xBF };
        File.WriteAllBytes(path, bom.Concat(Utf8NoBom(ValidJson)).ToArray());

        var r = WorldInfoStore.Load(path);

        Assert.Equal(WorldInfoLoadStatus.Ok, r.Status);
        Assert.NotNull(r.Info);
        Assert.Equal(42L, r.Info!.Seed);
        Assert.Equal(1.5, r.Info.PlayerX);
        Assert.Equal(2.0, r.Info.PlayerY);
        Assert.Equal(3.0, r.Info.PlayerZ);
        Assert.Equal(7L, r.Info.TickCount);
        Assert.Null(r.BackupPath);
        Assert.True(File.Exists(path), "BOM 付きの読み込みで元のファイルが消えた");
    }
}
