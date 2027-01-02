using System.Text.Json;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// world.json の読み込み・保存の境界（空、空白だけ、未知のルートキー、数値でない退避接尾辞）。
// コードが明示的に扱う場合だけを確かめる。
public class WorldInfoEdgeTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbtest_edge_" + Guid.NewGuid());

    public WorldInfoEdgeTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private string WorldPath => Path.Combine(_dir, "world.json");

    // 空のファイル、空白だけのファイルは JSON として読めないので、退避されて Unreadable になる
    [Theory]
    [InlineData("")]
    [InlineData("   \n\t ")]
    public void EmptyOrWhitespaceWorldJson_IsUnreadable_AndMovedToCorruptBackup(string content)
    {
        File.WriteAllText(WorldPath, content);

        var r = WorldInfoStore.Load(WorldPath, new DateTime(2024, 1, 2, 3, 4, 5));

        Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
        Assert.Null(r.Info);
        Assert.False(r.MayWriteWorldInfo);
        Assert.False(File.Exists(WorldPath));
        Assert.NotNull(r.BackupPath);
        Assert.Equal(Path.Combine(_dir, "world.json.corrupt-20240102030405"), r.BackupPath);
        Assert.Equal(content, File.ReadAllText(r.BackupPath!));
    }

    // 未知のルートキーは読み込みで捨てず、保存のときに元の値のまま残す
    [Fact]
    public void UnknownRootKey_IsCarriedOverOnSave()
    {
        File.WriteAllText(WorldPath,
            "{\"Seed\":5,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0,\"Mod\":{\"name\":\"x\",\"n\":[1,2]}}");

        var loaded = WorldInfoStore.Load(WorldPath);
        Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);

        var saved = WorldInfoStore.Save(WorldPath, new WorldInfo(5, 1, 2, 3, 10));
        Assert.True(saved.Ok, saved.Error);

        using var doc = JsonDocument.Parse(File.ReadAllText(WorldPath));
        Assert.Equal("{\"name\":\"x\",\"n\":[1,2]}", doc.RootElement.GetProperty("Mod").GetRawText());
        Assert.Equal(10, doc.RootElement.GetProperty("TickCount").GetInt64());
    }

    // 退避名の接尾辞が数値でなければ、番号付きの退避より古い扱いになる。
    // world.json が無いとき、退避ファイルがあれば Unreadable として退避先を返す
    [Fact]
    public void BackupWithNonNumericSuffix_IsReportedAsBackupWhenItIsTheOnlyOne()
    {
        var backup = Path.Combine(_dir, "world.json.corrupt-20240102030405-abc");
        File.WriteAllText(backup, "{broken");

        var r = WorldInfoStore.Load(WorldPath);

        Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
        Assert.Equal(backup, r.BackupPath);
        Assert.NotNull(r.ChunkSaveRefusedReason);
        Assert.True(File.Exists(backup));
    }

    // 数値の接尾辞（-2）が付いた退避は、数値でない接尾辞（-abc）より新しい扱いで選ばれる
    [Fact]
    public void NumberedBackup_WinsOverNonNumericSuffix_WithSameTimestamp()
    {
        var nonNumeric = Path.Combine(_dir, "world.json.corrupt-20240102030405-abc");
        var numbered = Path.Combine(_dir, "world.json.corrupt-20240102030405-2");
        File.WriteAllText(nonNumeric, "{broken");
        File.WriteAllText(numbered, "{broken");

        var r = WorldInfoStore.Load(WorldPath);

        Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
        Assert.Equal(numbered, r.BackupPath);
    }
}
