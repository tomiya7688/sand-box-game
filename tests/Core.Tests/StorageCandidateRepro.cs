using System.Text;
using System.Text.Json;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 保存層（src/Core/Storage/WorldInfoStore.cs）の候補の再現テスト。候補 1・3 は直していない。
// 候補 1・3 のテストは「現状の動き」を期待値にする。候補 2 は直したので、直した後の動きを期待値にする。
// 名前に CANDIDATE を含むものは、候補どおりの動きを再現できたもの。
public class StorageCandidateRepro : IDisposable
{
    private const string Known = "\"Seed\":42,\"PlayerX\":1,\"PlayerY\":2,\"PlayerZ\":3,\"TickCount\":100";
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbcand_" + Guid.NewGuid());

    public StorageCandidateRepro() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private string PathIn(string name = "world.json") => Path.Combine(_dir, name);

    // 指定のバイト列をそのまま書く（UTF-8 として不正なバイトを含められるように）
    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);

    // ---- 候補 1: 不正な UTF-8 が黙って U+FFFD に置き換わる（:264 の読込、:90 の保存時の再読込） ----

    // 現状: 不正なバイト（0xFF）を含む world.json も、読込は Ok で通る。エラーも警告も出ない。
    [Fact]
    public void CANDIDATE1_InvalidUtf8InGenerator_LoadsOkWithReplacementChar()
    {
        var path = PathIn();
        var prefix = Bytes("{" + Known + ",\"Generator\":\"base:");
        var suffix = Bytes("\"}");
        File.WriteAllBytes(path, prefix.Concat(new byte[] { 0xFF }).Concat(suffix).ToArray());

        var result = WorldInfoStore.Load(path, new DateTime(2026, 1, 2, 3, 4, 5));

        Assert.Equal(WorldInfoLoadStatus.Ok, result.Status);
        Assert.Null(result.BackupPath);
        Assert.Equal("base:\uFFFD", result.Info!.Generator);
        Assert.DoesNotContain(result.Warnings, w => w.Contains("UTF-8") || w.Contains("不正"));
    }

    // 現状: 未知の項目（Note）の不正バイトは、保存時の再読込（ReadAllText）で U+FFFD になって書き戻される。
    // 元のバイト列は残らず、保存は成功として返る。
    [Fact]
    public void CANDIDATE1_InvalidUtf8InUnknownKey_SaveWritesReplacementCharBack()
    {
        var path = PathIn();
        var prefix = Bytes("{" + Known + ",\"Note\":\"AB");
        var suffix = Bytes("CD\"}");
        File.WriteAllBytes(path, prefix.Concat(new byte[] { 0xFF }).Concat(suffix).ToArray());

        var save = WorldInfoStore.Save(path, new WorldInfo(42, 1, 2, 3, 100));

        Assert.True(save.Ok);
        var after = File.ReadAllBytes(path);
        Assert.DoesNotContain((byte)0xFF, after);
        using var doc = JsonDocument.Parse(after);
        Assert.Equal("AB\uFFFDCD", doc.RootElement.GetProperty("Note").GetString());
    }

    // ---- 候補 2（直した）: 型が違う任意項目だけを既定値で扱い、警告を出す。必須項目の型違いは隔離する ----

    [Theory]
    [InlineData("Health", "\"full\"")]
    [InlineData("Health", "1.5")]
    [InlineData("Health", "99999999999")]
    [InlineData("Hunger", "\"low\"")]
    [InlineData("Hunger", "{}")]
    [InlineData("GeneratorFingerprint", "123")]
    [InlineData("Inventory", "\"none\"")]
    [InlineData("Inventory", "[1]")]
    [InlineData("Inventory", "{\"base:stone_item\":\"many\"}")]
    [InlineData("Inventory", "{\"base:stone_item\":null}")]
    public void CANDIDATE2_OptionalWrongType_LoadsWithDefaultAndWarns(string field, string value)
    {
        var path = PathIn();
        var text = "{" + Known + ",\"" + field + "\":" + value + "}";
        File.WriteAllText(path, text);

        var result = WorldInfoStore.Load(path, new DateTime(2026, 1, 2, 3, 4, 5));

        Assert.Equal(WorldInfoLoadStatus.Ok, result.Status);
        Assert.Equal(new WorldInfo(42, 1, 2, 3, 100), result.Info);
        Assert.Contains(result.Warnings, w => w.Contains(field));
        Assert.Null(result.BackupPath);
        Assert.True(result.MayWriteWorldInfo);
        Assert.Equal(text, File.ReadAllText(path)); // 読込はファイルを変えない
    }

    // 他の任意項目は、そのまま読める
    [Fact]
    public void CANDIDATE2_OptionalWrongType_KeepsOtherOptionalFields()
    {
        var path = PathIn();
        File.WriteAllText(path, "{" + Known + ",\"Health\":\"full\",\"Hunger\":7,\"Inventory\":{\"base:stone_item\":2}}");

        var result = WorldInfoStore.Load(path, new DateTime(2026, 1, 2, 3, 4, 5));

        Assert.Null(result.Info!.Health);
        Assert.Equal(7, result.Info.Hunger);
        Assert.Equal(2, result.Info.Inventory!["base:stone_item"]);
        Assert.Single(result.Warnings);
    }

    // 保存は止まらない。値が null のまま保存すれば、元の値は残る（#442）
    [Fact]
    public void CANDIDATE2_OptionalWrongType_SaveIfAllowedWrites()
    {
        var path = PathIn();
        File.WriteAllText(path, "{" + Known + ",\"Hunger\":\"low\"}");
        var result = WorldInfoStore.Load(path, new DateTime(2026, 1, 2, 3, 4, 5));
        var chunks = new AutosaveResult(Array.Empty<ChunkPos>(), Array.Empty<ChunkPos>(), null, Array.Empty<string>());

        var saved = WorldInfoStore.SaveIfAllowed(path, result.Status, new WorldInfo(42, 1, 2, 3, 101), chunks, 0);

        Assert.True(saved!.Ok);
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(101, doc.RootElement.GetProperty("TickCount").GetInt64());
        Assert.Equal("low", doc.RootElement.GetProperty("Hunger").GetString());
    }

    // 必須項目の型違いは、今まで通り隔離する
    [Theory]
    [InlineData("Seed")]
    [InlineData("PlayerX")]
    [InlineData("PlayerY")]
    [InlineData("PlayerZ")]
    [InlineData("TickCount")]
    public void CANDIDATE2_RequiredWrongType_QuarantinesAndUnreadable(string field)
    {
        var path = PathIn();
        var parts = Known.Split(',').Select(p => p.StartsWith("\"" + field + "\"") ? "\"" + field + "\":\"x\"" : p);
        File.WriteAllText(path, "{" + string.Join(",", parts) + ",\"Health\":\"full\"}");

        var result = WorldInfoStore.Load(path, new DateTime(2026, 1, 2, 3, 4, 5));

        Assert.Equal(WorldInfoLoadStatus.Unreadable, result.Status);
        Assert.Null(result.Info);
        Assert.NotNull(result.BackupPath);
        Assert.False(File.Exists(path));
        Assert.False(result.MayWriteWorldInfo);
    }

    // ---- 候補 3: インベントリの検査が下限だけ（:379）。上限と鍵の有効性を見ていない ----

    // 現状: 個数の上限（int.MaxValue）を超える値はないが、int.MaxValue はそのまま Ok で読める（上限の検査はない）。
    [Fact]
    public void CANDIDATE3_InventoryHugeCount_LoadsOkWithoutUpperBound()
    {
        var path = PathIn();
        File.WriteAllText(path, "{" + Known + ",\"Inventory\":{\"base:stone_item\":2147483647}}");

        var result = WorldInfoStore.Load(path, new DateTime(2026, 1, 2, 3, 4, 5));

        Assert.Equal(WorldInfoLoadStatus.Ok, result.Status);
        Assert.Equal(int.MaxValue, result.Info!.Inventory!["base:stone_item"]);
    }

    // 現状: 存在しない項目 ID（鍵の有効性を見ていない）も Ok で読める。
    [Fact]
    public void CANDIDATE3_InventoryUnknownItemId_LoadsOkWithoutKeyValidation()
    {
        var path = PathIn();
        File.WriteAllText(path, "{" + Known + ",\"Inventory\":{\"nope:unknown_item\":5}}");

        var result = WorldInfoStore.Load(path, new DateTime(2026, 1, 2, 3, 4, 5));

        Assert.Equal(WorldInfoLoadStatus.Ok, result.Status);
        Assert.Equal(5, result.Info!.Inventory!["nope:unknown_item"]);
    }

    // 現状: 空文字の鍵も Ok で読める（鍵の形も見ていない）。
    [Fact]
    public void CANDIDATE3_InventoryEmptyKey_LoadsOkWithoutKeyValidation()
    {
        var path = PathIn();
        File.WriteAllText(path, "{" + Known + ",\"Inventory\":{\"\":3}}");

        var result = WorldInfoStore.Load(path, new DateTime(2026, 1, 2, 3, 4, 5));

        Assert.Equal(WorldInfoLoadStatus.Ok, result.Status);
        Assert.Equal(3, result.Info!.Inventory![""]);
    }

    // 対照（下限は見ている）: 個数 0 は読めない扱いになり、退避される。
    [Fact]
    public void InventoryZeroCount_IsRejectedAsUnreadable_LowerBoundIsChecked()
    {
        var path = PathIn();
        File.WriteAllText(path, "{" + Known + ",\"Inventory\":{\"base:stone_item\":0}}");

        var result = WorldInfoStore.Load(path, new DateTime(2026, 1, 2, 3, 4, 5));

        Assert.Equal(WorldInfoLoadStatus.Unreadable, result.Status);
        Assert.NotNull(result.BackupPath);
    }
}
