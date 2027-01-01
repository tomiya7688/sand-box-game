using SandBox.Core;
using SandBox.Core.Art;

namespace Core.Tests;

/// <summary>テストデータの絶対パス。</summary>
internal static class TestPaths
{
    private static string Data(string name) => Path.Combine(AppContext.BaseDirectory, "TestData", name);
    public static string ModsRoot => Data("mods");
    public static string ModsRootWithBroken => Data("mods_bad");
    public static string ModsRootDuplicate => Data("mods_dup");
    public static string ModsRootDanglingItem => Data("mods_dangling");
    public static string ModsRootBadBehavior => Data("mods_bad_behavior");
}

public class ModLoaderTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "modloader_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    // 一時 mod を作って読み込み、レポートとレジストリを返す
    private (LoadReport report, BlockRegistry blocks, ItemRegistry items) LoadTemp(string kind, string file, string json, string mod = "x")
    {
        var dir = Path.Combine(_tmp, mod, kind);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, file), json);
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        new ModLoader(blocks, items, report).LoadMods(_tmp);
        return (report, blocks, items);
    }

    [Fact]
    public void LoadMods_ReadsBlocksAndItems()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        new ModLoader(blocks, items, report).LoadMods(TestPaths.ModsRoot);
        Assert.True(blocks.TryIdOf("base:stone", out var id));
        Assert.Equal(new Color32(128, 128, 128), blocks.Get(id).Color);
        Assert.True(blocks.Get(id).IsOpaque);
        Assert.True(items.TryIdOf("base:stone_item", out var itemId));
        Assert.Equal(id, items.Get(itemId).PlacesBlock);
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void BrokenJson_IsSkippedWithWarning_OthersStillLoad()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report).LoadMods(TestPaths.ModsRootWithBroken);
        Assert.True(blocks.TryIdOf("bad:good", out _));
        Assert.False(blocks.TryIdOf("bad:broken", out _));
        Assert.NotEmpty(report.Warnings);
    }

    [Fact]
    public void DuplicateId_KeepsFirstAndWarns()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report).LoadMods(TestPaths.ModsRootDuplicate);
        // 残す側の定義は #105 で判断が未決（先勝ちをやめるかどうか）。ここでは、捨てたことが黙って起きないことだけ見る。
        // 先勝ちは現在の仕様として固定している（#176）。方針を変えるときは、この検査も一緒に変える。
        var warning = Assert.Single(report.Warnings);
        Assert.Contains("dup:same", warning);
        Assert.Equal(new Color32(1, 2, 3), blocks.Get(blocks.IdOf("dup:same")).Color);
    }

    [Fact]
    public void ItemWithMissingBlock_IsSkippedWithWarning()
    {
        var report = new LoadReport();
        var items = new ItemRegistry();
        new ModLoader(new BlockRegistry(), items, report).LoadMods(TestPaths.ModsRootDanglingItem);
        Assert.False(items.TryIdOf("bad:item", out _));
        Assert.NotEmpty(report.Warnings);
    }

    [Fact]
    public void MissingModsRoot_WarnsWithoutThrowing()
    {
        var report = new LoadReport();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report).LoadMods(Path.Combine(_tmp, "nope"));
        Assert.NotEmpty(report.Warnings);
    }

    [Theory]
    [InlineData("{}")]                                                    // id 欠落
    [InlineData("{\"id\":\"x:y\"}")]                                      // color 欠落
    [InlineData("{\"id\":5,\"color\":[1,2,3]}")]                          // id の型違い
    [InlineData("{\"id\":\"BAD ID\",\"color\":[1,2,3]}")]                 // 不正な ID
    [InlineData("{\"id\":\"x:y\",\"color\":[1,2]}")]                      // 要素数違い
    [InlineData("{\"id\":\"x:y\",\"color\":[1,2,300]}")]                  // 範囲外
    [InlineData("{\"id\":\"x:y\",\"color\":[1,2,\"a\"]}")]                // 要素の型違い
    [InlineData("{\"id\":\"x:y\",\"color\":[1,2,1.5]}")]                  // 非整数
    [InlineData("{\"id\":\"x:y\",\"color\":[1,2,3],\"opaque\":\"yes\"}")] // opaque の型違い
    [InlineData("[1,2,3]")]                                               // ルートが配列
    [InlineData("")]                                                      // 空ファイル
    public void InvalidBlock_IsSkippedWithWarning(string json)
    {
        var (report, blocks, _) = LoadTemp("blocks", "a.json", json);
        Assert.Equal(1, blocks.Count);
        Assert.Single(report.Warnings);
    }

    [Fact]
    public void BlockOpaqueDefaultsToTrue_AndCanBeFalse()
    {
        var (_, blocks, _) = LoadTemp("blocks", "a.json", "{\"id\":\"x:glass\",\"opaque\":false,\"color\":[1,2,3]}");
        Assert.False(blocks.Get(blocks.IdOf("x:glass")).IsOpaque);
    }

    [Fact]
    public void AirBlockJson_IsIgnoredWithWarning()
    {
        var (report, blocks, _) = LoadTemp("blocks", "air.json", "{\"id\":\"base:air\",\"color\":[1,2,3]}", "base");
        Assert.Equal(1, blocks.Count);
        Assert.Single(report.Warnings);
        Assert.False(blocks.Get(0).IsOpaque);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"id\":\"BAD\"}")]
    [InlineData("{\"id\":\"x:y\",\"places_block\":5}")]
    [InlineData("{\"id\":\"x:y\",\"places_block\":\"BAD\"}")]
    [InlineData("{ broken")]
    public void InvalidItem_IsSkippedWithWarning(string json)
    {
        var (report, _, items) = LoadTemp("items", "a.json", json);
        Assert.Equal(0, items.Count);
        Assert.Single(report.Warnings);
    }

    [Fact]
    public void ItemWithoutPlacesBlock_Loads()
    {
        var (report, _, items) = LoadTemp("items", "a.json", "{\"id\":\"x:stick\"}");
        Assert.Null(items.Get(items.IdOf("x:stick")).PlacesBlock);
        Assert.Empty(report.Warnings);
    }

    [Fact]
    public void DuplicateItem_KeepsFirstAndWarns()
    {
        var dir = Path.Combine(_tmp, "x", "items");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "a.json"), "{\"id\":\"x:i\"}");
        File.WriteAllText(Path.Combine(dir, "b.json"), "{\"id\":\"x:i\"}");
        var report = new LoadReport();
        var items = new ItemRegistry();
        new ModLoader(new BlockRegistry(), items, report).LoadMods(_tmp);
        Assert.Equal(1, items.Count);
        Assert.Single(report.Warnings);
    }

    [Fact]
    public void LoneSurrogateId_IsSkippedWithWarning_SiblingStillLoads()
    {
        var dir = Path.Combine(_tmp, "x", "blocks");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "a.json"), "{\"id\":\"\\ud800\",\"color\":[1,2,3]}");
        File.WriteAllText(Path.Combine(dir, "b.json"), "{\"id\":\"x:ok\",\"color\":[1,2,3]}");
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report).LoadMods(_tmp);
        Assert.True(blocks.TryIdOf("x:ok", out _));
        Assert.Equal(2, blocks.Count);
        Assert.Single(report.Warnings);
    }

    [Fact]
    public void LoneSurrogateInItem_IsSkippedWithWarning()
    {
        var (report, _, items) = LoadTemp("items", "a.json", "{\"id\":\"x:y\",\"places_block\":\"\\ud800\"}");
        Assert.Equal(0, items.Count);
        Assert.Single(report.Warnings);
    }

    [Fact]
    public void NullPlacesBlock_IsTreatedAsAbsent()
    {
        var (report, _, items) = LoadTemp("items", "a.json", "{\"id\":\"x:y\",\"places_block\":null}");
        Assert.Null(items.Get(items.IdOf("x:y")).PlacesBlock);
        Assert.Single(report.Warnings); // Issue #60: null は警告 1 件
    }

    [Fact]
    public void BlockNamespaceDifferentFromModFolder_WarnsOnceAndStillLoads()
    {
        var dir = Path.Combine(_tmp, "aaa", "blocks");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "stone.json"), "{\"id\":\"base:stone\",\"color\":[1,2,3]}");
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report).LoadMods(_tmp);
        Assert.True(blocks.TryIdOf("base:stone", out _));
        // #176 / #105: 登録された定義は、そのファイルの中身（色）と一致する。ID だけ見ても定義の取り違えは分からない。
        Assert.Equal(new Color32(1, 2, 3), blocks.Get(blocks.IdOf("base:stone")).Color);
        Assert.Single(report.Warnings);
    }

    [Fact]
    public void ItemNamespaceDifferentFromModFolder_WarnsOnceAndStillLoads()
    {
        var dir = Path.Combine(_tmp, "aaa", "items");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "stone.json"), "{\"id\":\"base:stone_item\"}");
        var report = new LoadReport();
        var items = new ItemRegistry();
        new ModLoader(new BlockRegistry(), items, report).LoadMods(_tmp);
        Assert.True(items.TryIdOf("base:stone_item", out _));
        Assert.Single(report.Warnings);
    }

    [Fact]
    public void RegistryFull_WarnsInsteadOfThrowing()
    {
        var blocks = new BlockRegistry();
        for (int i = blocks.Count; i <= ushort.MaxValue; i++)
            blocks.Register(new BlockDefinition("f:b" + i, true, new Color32(0, 0, 0)));
        var dir = Path.Combine(_tmp, "x", "blocks");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "a.json"), "{\"id\":\"x:over\",\"color\":[1,2,3]}");
        var report = new LoadReport();
        new ModLoader(blocks, new ItemRegistry(), report).LoadMods(_tmp);
        Assert.False(blocks.TryIdOf("x:over", out _));
        Assert.Single(report.Warnings);
    }

    [Fact]
    public void SameArtInThreeMods_WarningNamesEveryMod_FirstWins()
    {
        // 同名の絵が 3 つの mod にある。警告は先勝ち（mod_a）と、捨てる側（mod_b, mod_c）の全部の名前を書く
        var png = PngEncoder.Encode(new ArtCanvas(16));
        foreach (var mod in new[] { "mod_a", "mod_b", "mod_c" })
        {
            var tex = Path.Combine(_tmp, mod, "textures");
            Directory.CreateDirectory(tex);
            File.WriteAllBytes(Path.Combine(tex, "mine.png"), png);
            var blockDir = Path.Combine(_tmp, mod, "blocks");
            Directory.CreateDirectory(blockDir);
            File.WriteAllText(Path.Combine(blockDir, "a.json"), $"{{\"id\":\"{mod}:b\",\"color\":[1,2,3],\"texture\":\"art:mine\"}}");
        }
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report).LoadMods(_tmp);
        Assert.Equal(new[] { "mine" }, blocks.ArtTextureNames);
        var warning = Assert.Single(report.Warnings);
        Assert.Contains("mod_a", warning);
        Assert.Contains("mod_b", warning);
        Assert.Contains("mod_c", warning);
    }

    [Fact]
    public void UserNamespaceModStructureAndPlayerStructureWithSameIdWarnsAndTryGetReturnsPlayer()
    {
        // mod フォルダ名 "user" の構造物 house（ID user:house）と、プレイヤーの構造物 house（ID user:house）が衝突する
        var modRoot = Path.Combine(_tmp, "mods");
        Directory.CreateDirectory(Path.Combine(modRoot, "base", "blocks"));
        Directory.CreateDirectory(Path.Combine(modRoot, "user", "structures"));
        File.WriteAllText(Path.Combine(modRoot, "base", "blocks", "stone.json"), "{ \"id\": \"base:stone\", \"opaque\": true, \"color\": [128, 128, 128] }");
        File.WriteAllText(Path.Combine(modRoot, "user", "structures", "house.json"), "{\"format\":1,\"size\":[1,1,1],\"palette\":[\"base:stone\"],\"cells\":[{\"p\":[0,0,0],\"b\":0}]}");
        var blocks = new BlockRegistry();
        var structures = new StructureLibrary();
        var report = new LoadReport();
        new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry(), structures).LoadMods(modRoot);
        Assert.Empty(report.Warnings);

        var store = new StructureStore(Path.Combine(_tmp, "player"));
        store.Save("house", StructureTestKit.Box(1, 1, 1, new StructureCell(0, 0, 0, "base:stone", null)));
        structures.RefreshPlayer(store, blocks, report);

        var warning = Assert.Single(report.Warnings);
        Assert.Contains("user:house", warning);
        // 今の挙動の維持: TryGet はプレイヤー側を返す（mod 側は隠れるが、警告で気づける）
        Assert.True(structures.TryGet("user:house", out var entry));
        Assert.False(entry.IsReadOnly);
    }

    [Fact]
    public void DuplicateBlockId_WarningNamesIdAndDroppedLaterFile()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report).LoadMods(TestPaths.ModsRootDuplicate);
        // ファイル名順に読み、先に読んだ a.json が残り、後の b.json が捨てられる
        var warning = Assert.Single(report.Warnings);
        Assert.Contains("ブロック ID が重複しています: dup:same", warning);
        Assert.Contains("b.json", warning);
    }

    [Fact]
    public void BlockNamespaceDifferentFromModFolder_WarningNamesNamespaceFolderAndId()
    {
        var dir = Path.Combine(_tmp, "aaa", "blocks");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "stone.json"), "{\"id\":\"base:stone\",\"color\":[1,2,3]}");
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report).LoadMods(_tmp);
        var warning = Assert.Single(report.Warnings);
        Assert.Contains("stone.json", warning);
        Assert.Contains("ID の名前空間 'base' が mod フォルダ名 'aaa' と違います: base:stone", warning);
    }

    [Fact]
    public void ItemNamespaceDifferentFromModFolder_WarningNamesNamespaceFolderAndId()
    {
        var dir = Path.Combine(_tmp, "aaa", "items");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "stone.json"), "{\"id\":\"base:stone_item\"}");
        var report = new LoadReport();
        var items = new ItemRegistry();
        new ModLoader(new BlockRegistry(), items, report).LoadMods(_tmp);
        var warning = Assert.Single(report.Warnings);
        Assert.Contains("stone.json", warning);
        Assert.Contains("ID の名前空間 'base' が mod フォルダ名 'aaa' と違います: base:stone_item", warning);
    }

    [Fact]
    public void MissingBehavior_WarningNamesFileAndBehaviorId_AndBlockBehaviorBecomesNull()
    {
        var (report, blocks, _) = LoadTemp("blocks", "a.json", "{\"id\":\"x:y\",\"color\":[1,2,3],\"behavior\":\"x:nope\"}");
        var warning = Assert.Single(report.Warnings);
        Assert.Contains("a.json", warning);
        Assert.Contains("behavior が存在しない行動定義を指しています: x:nope", warning);
        // 定義は残し、行動だけ外す
        Assert.Null(blocks.Get(blocks.IdOf("x:y")).Behavior);
    }
}
