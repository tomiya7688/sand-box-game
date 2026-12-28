using System.Text;
using System.Text.Json;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 保存層（src/Core/Storage/WorldInfoStore.cs）の候補の再現テスト。直さない。
// 各テストは「現状の動き」を期待値にする。直すべき動きを期待値にはしていない。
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

    // ---- 候補 2: 任意項目の型が違うと、world.json 全体が隔離され保存が止まる（:297 → :321 → :332） ----

    // 現状: Health が文字列（"full"）だと Deserialize が失敗し、ファイルは退避されて Unreadable になる。
    [Fact]
    public void CANDIDATE2_OptionalHealthWrongType_QuarantinesWholeFileAndUnreadable()
    {
        var path = PathIn();
        File.WriteAllText(path, "{" + Known + ",\"Health\":\"full\"}");

        var result = WorldInfoStore.Load(path, new DateTime(2026, 1, 2, 3, 4, 5));

        Assert.Equal(WorldInfoLoadStatus.Unreadable, result.Status);
        Assert.Null(result.Info);
        Assert.NotNull(result.BackupPath);
        Assert.False(File.Exists(path));
        Assert.True(File.Exists(result.BackupPath));
        Assert.False(result.MayWriteWorldInfo);
    }

    // 現状: 隔離された後は、定期保存（SaveIfAllowed）が world.json を書かずに null を返す（保存が止まる）。
    [Fact]
    public void CANDIDATE2_OptionalHealthWrongType_SaveIfAllowedDoesNotWrite()
    {
        var path = PathIn();
        File.WriteAllText(path, "{" + Known + ",\"Hunger\":\"low\"}");
        var result = WorldInfoStore.Load(path, new DateTime(2026, 1, 2, 3, 4, 5));
        var chunks = new AutosaveResult(Array.Empty<ChunkPos>(), Array.Empty<ChunkPos>(), null, Array.Empty<string>());

        var saved = WorldInfoStore.SaveIfAllowed(path, result.Status, new WorldInfo(42, 1, 2, 3, 101), chunks, 0);

        Assert.Null(saved);
        Assert.False(File.Exists(path));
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
