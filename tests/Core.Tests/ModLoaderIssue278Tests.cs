using System.IO;
using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

// #278: MOD 読み込みの名前空間検査、絵の重複警告の出し方、未到達状態の検出。
public class ModLoaderIssue278Tests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "modload278_" + Guid.NewGuid().ToString("N"));

    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    private string Put(string mod, string sub, string file, string text)
    {
        var dir = Path.Combine(_root, mod, sub);
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, file);
        File.WriteAllText(path, text);
        return path;
    }

    private void PutPng(string mod, string name)
    {
        var dir = Path.Combine(_root, mod, "textures");
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), PngEncoder.Encode(new byte[1024], 16, 16));
    }

    private (LoadReport Report, BlockRegistry Blocks, BehaviorRegistry Behaviors) Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var behaviors = new BehaviorRegistry();
        new ModLoader(blocks, new ItemRegistry(), report, behaviors, new AnimationRegistry(), new StructureLibrary()).LoadMods(_root);
        return (report, blocks, behaviors);
    }

    // ---- 1. 名前空間の検査 ----

    [Fact]
    public void BehaviorNamespaceDifferentFromModFolder_Warns()
    {
        Put("aaa", "behaviors", "d.json", """{ "id": "base:d", "initial": "a", "states": { "a": { "transitions": [] } } }""");
        var (report, _, _) = Load();
        Assert.Contains(report.Warnings, w => w.Contains("ID の名前空間 'base' が mod フォルダ名 'aaa' と違います: base:d"));
    }

    [Fact]
    public void AnimationNamespaceDifferentFromModFolder_Warns()
    {
        Put("aaa", "animations", "a.json", """{"id":"base:a","duration":1,"keyframes":[{"time":0},{"time":1}]}""");
        var (report, _, _) = Load();
        Assert.Contains(report.Warnings, w => w.Contains("ID の名前空間 'base' が mod フォルダ名 'aaa' と違います: base:a"));
    }

    [Theory]
    [InlineData("blocks", """{"id":"mod:stone","color":[1,2,3]}""")]
    [InlineData("items", """{"id":"mod:stone_item"}""")]
    [InlineData("behaviors", """{ "id": "mod:d", "initial": "a", "states": { "a": { "transitions": [] } } }""")]
    [InlineData("animations", """{"id":"mod:a","duration":1,"keyframes":[{"time":0},{"time":1}]}""")]
    public void InvalidModFolderName_WarnsForEveryKind(string kind, string json)
    {
        // "Mod" は名前空間の規則（英小文字・数字・_ のみ）に合わないフォルダ名
        Put("Mod", kind, "x.json", json);
        var (report, _, _) = Load();
        Assert.Contains(report.Warnings, w => w.Contains("mod フォルダ名 'Mod' が不正"));
    }

    [Theory]
    [InlineData("my-mod", true)]
    [InlineData("my_mod2", false)]
    public void ModFolderNameHyphen_WarnsOnlyOutsideNamespacedIdRule(string mod, bool warns)
    {
        // "my-mod:stone" は ID 自体が不正で先に弾かれるので、- のフォルダでは有効な ID を使う
        var ns = warns ? "base" : mod;
        Put(mod, "blocks", "x.json", $$"""{"id":"{{ns}}:stone","color":[1,2,3]}""");
        var (report, _, _) = Load();
        var expected = $"mod フォルダ名 '{mod}' が不正（英小文字・数字・_ のみ）";
        if (warns) Assert.Contains(report.Warnings, w => w.Contains(expected));
        else Assert.DoesNotContain(report.Warnings, w => w.Contains("が不正（英小文字"));
    }

    // ---- 2. 絵の重複警告は、採用されたときだけ出す ----

    [Fact]
    public void DuplicateArt_NotAdopted_DoesNotClaimItIsUsed()
    {
        // aaa が絵の升を使い切る。bbb の x.png は採用されず（升が満杯で block の texture は外れる）、
        // 「先の絵を使う」という警告を出してはいけない。
        var capacity = TextureAtlasLayout.ArtCapacity;
        PutPng("aaa", "x");
        PutPng("bbb", "x");
        for (int i = 1; i <= capacity; i++)
        {
            PutPng("aaa", $"n{i}");
            Put("aaa", "blocks", $"n{i:00}.json", $$"""{ "id": "aaa:n{{i}}", "opaque": true, "color": [1,2,3], "texture": "art:n{{i}}" }""");
        }
        Put("bbb", "blocks", "x.json", """{ "id": "bbb:xb", "opaque": true, "color": [1,2,3], "texture": "art:x" }""");
        var (report, blocks, _) = Load();
        Assert.DoesNotContain(report.Warnings, w => w.Contains("絵 'x' が mod"));
        Assert.DoesNotContain("x", blocks.ArtTextureNames);
        Assert.True(blocks.TryIdOf("bbb:xb", out var id));
        Assert.Null(blocks.Get(id).Texture);
    }

    // ---- 3. 条件が必ず偽の遷移は、未到達の判定で「たどれない」扱いにする ----

    [Theory]
    [InlineData("""{"neighbor":{"dir":"east","block":"t:nope"}}""")]
    [InlineData("""{"all":[{"neighbor":{"dir":"east","block":"t:nope"}},{"timer":3}]}""")]
    public void StateOnlyReachedByNeverTransition_IsReportedUnreachable(string when)
    {
        Put("m", "behaviors", "d.json",
            "{ \"id\": \"m:d\", \"initial\": \"a\", \"states\": {"
            + " \"a\": { \"transitions\": [ { \"when\": " + when + ", \"to\": \"b\" } ] },"
            + " \"b\": { \"transitions\": [] } } }");
        var (report, _, _) = Load();
        Assert.Contains(report.Warnings, w => w.Contains("neighbor.block が存在しない"));
        Assert.Contains(report.Warnings, w => w.Contains("行動定義 m:d: 状態 b は initial（a）からどの遷移でも入れません"));
    }
}
