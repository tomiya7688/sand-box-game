using System.IO;
using System.Linq;
using System.Text;
using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

// mods フォルダ経由（ModLoader.LoadMods）の境界入力の探索（テストのみ）。
// 文書化どおりなら PASS、食い違うものは失敗テストとして残す（修正はしない）。
public class ModJsonEdgeHuntTests2 : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "edgehunt2_" + Guid.NewGuid().ToString("N"));

    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    private string PutText(string mod, string sub, string file, string text)
    {
        var dir = Path.Combine(_root, mod, sub);
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, file);
        File.WriteAllText(path, text, new UTF8Encoding(false));
        return path;
    }

    private string PutBytes(string mod, string sub, string file, byte[] bytes)
    {
        var dir = Path.Combine(_root, mod, sub);
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, file);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static byte[] WithBom(string text) => new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes(text)).ToArray();

    private void PutPng(string mod, string name)
    {
        var dir = Path.Combine(_root, mod, "textures");
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), PngEncoder.Encode(new byte[1024], 16, 16));
    }

    private sealed record Loaded(LoadReport Report, BlockRegistry Blocks, BehaviorRegistry Behaviors, AnimationRegistry Animations, ItemRegistry Items, ModLoader Loader);

    private Loaded Load()
    {
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var behaviors = new BehaviorRegistry();
        var animations = new AnimationRegistry();
        var items = new ItemRegistry();
        var loader = new ModLoader(blocks, items, report, behaviors, animations, new StructureLibrary());
        loader.LoadMods(_root);
        return new Loaded(report, blocks, behaviors, animations, items, loader);
    }

    // ---- 1. 空の texture 名 ----

    [Fact]
    public void Block_EmptyTextureString_DroppedWithWarning()
    {
        PutText("t", "blocks", "b.json", "{\"id\":\"t:b\",\"color\":[1,2,3],\"texture\":\"\"}");
        var r = Load();
        Assert.True(r.Blocks.TryIdOf("t:b", out var id));
        Assert.Null(r.Blocks.Get(id).Texture);
        Assert.Contains(r.Report.Warnings, w => w.Contains("texture が未知のパターン"));
    }

    [Fact]
    public void Block_ArtPrefixWithEmptyName_NotTreatedAsArt()
    {
        // "art:" は絵の名前が空。IsArt は false なので絵の探索（.png の検索）には入らず、未知のパターンとして捨てる。
        PutText("t", "blocks", "b.json", "{\"id\":\"t:b\",\"color\":[1,2,3],\"texture\":\"art:\"}");
        var r = Load();
        Assert.True(r.Blocks.TryIdOf("t:b", out var id));
        Assert.Null(r.Blocks.Get(id).Texture);
        Assert.Empty(r.Loader.ArtTexturePaths);
        Assert.Contains(r.Report.Warnings, w => w.Contains("texture が未知のパターン"));
    }

    [Fact]
    public void Block_EmptyFaceTexture_DroppedWithWarning()
    {
        PutText("t", "blocks", "b.json", "{\"id\":\"t:b\",\"color\":[1,2,3],\"textures\":{\"top\":\"\"}}");
        var r = Load();
        Assert.True(r.Blocks.TryIdOf("t:b", out var id));
        Assert.Null(r.Blocks.Get(id).Faces);
        Assert.Contains(r.Report.Warnings, w => w.Contains("textures.top が未知のパターン"));
    }

    [Fact]
    public void Block_EmptyFaceArtName_NotAdoptedAndWarned()
    {
        PutText("t", "blocks", "b.json", "{\"id\":\"t:b\",\"color\":[1,2,3],\"textures\":{\"top\":\"art:\",\"side\":\"speckle\"}}");
        var r = Load();
        Assert.True(r.Blocks.TryIdOf("t:b", out var id));
        var faces = r.Blocks.Get(id).Faces;
        Assert.NotNull(faces);
        Assert.Null(faces!.Top);
        Assert.Equal("speckle", faces.Side);
        Assert.Empty(r.Loader.ArtTexturePaths);
    }

    // ---- 2. 入れ子オブジェクトの重複キー ----

    [Fact]
    public void Block_DuplicateKeyInsideTextures_LaterValueUsedWithNote()
    {
        // BlockJson の文書: 入れ子 textures の重複は読込を止めず、後の値を使うと警告する。
        PutText("t", "blocks", "b.json", "{\"id\":\"t:b\",\"color\":[1,2,3],\"textures\":{\"top\":\"speckle\",\"top\":\"grain\"}}");
        var r = Load();
        Assert.True(r.Blocks.TryIdOf("t:b", out var id));
        Assert.Equal("grain", r.Blocks.Get(id).Faces?.Top);
        Assert.Contains(r.Report.Warnings, w => w.Contains("textures.top") && w.Contains("後の値"));
    }

    [Fact]
    public void Block_DuplicateKeyInsideShape_RejectedFromFile()
    {
        PutText("t", "blocks", "b.json", "{\"id\":\"t:b\",\"color\":[1,2,3],\"shape\":{\"group\":\"g\",\"group\":\"h\"}}");
        var r = Load();
        Assert.False(r.Blocks.TryIdOf("t:b", out _));
        Assert.Contains(r.Report.Warnings, w => w.Contains("重複"));
    }

    [Fact]
    public void Block_RootDuplicateKey_RejectedFromFile()
    {
        PutText("t", "blocks", "b.json", "{\"id\":\"t:b\",\"color\":[1,2,3],\"color\":[9,9,9]}");
        var r = Load();
        Assert.False(r.Blocks.TryIdOf("t:b", out _));
        Assert.Contains(r.Report.Warnings, w => w.Contains("キーが重複しています: color"));
    }

    [Fact]
    public void Animation_DuplicateKeyInsideKeyframe_RejectedFromFile()
    {
        PutText("t", "animations", "a.json",
            "{\"id\":\"t:a\",\"duration\":0.2,\"loop\":false,\"keyframes\":[{\"time\":0.0,\"time\":0.1,\"scale\":[1,1,1]},{\"time\":0.2,\"scale\":[1,1,1]}]}");
        var r = Load();
        Assert.False(r.Animations.TryGet("t:a", out _));
        Assert.Contains(r.Report.Warnings, w => w.Contains("重複"));
    }

    [Fact]
    public void Behavior_DuplicateKeyInsideState_RejectedFromFile()
    {
        PutText("t", "behaviors", "x.json",
            "{\"id\":\"t:x\",\"initial\":\"idle\",\"states\":{\"idle\":{\"animation\":\"t:a\",\"animation\":\"t:b\",\"transitions\":[]}}}");
        var r = Load();
        Assert.False(r.Behaviors.TryGet("t:x", out _));
        Assert.Contains(r.Report.Warnings, w => w.Contains("重複"));
    }

    // ---- 3. color の範囲外の数 ----

    [Theory]
    [InlineData("[256,0,0]")]
    [InlineData("[-1,0,0]")]
    [InlineData("[2147483648,0,0]")]
    [InlineData("[1.5,0,0]")]
    [InlineData("[\"255\",0,0]")]
    public void Block_ColorOutOfRange_RejectedFromFile(string color)
    {
        PutText("t", "blocks", "b.json", "{\"id\":\"t:b\",\"color\":" + color + "}");
        var r = Load();
        Assert.False(r.Blocks.TryIdOf("t:b", out _));
        Assert.Contains(r.Report.Warnings, w => w.Contains("color の要素は 0〜255 の整数"));
    }

    [Theory]
    [InlineData("[1e2,0,0]", 100)]
    [InlineData("[255.0,0,0]", 255)]
    [InlineData("[-0,0,0]", 0)]
    public void Block_ColorIntegerValuedNumberForms_AcceptedAsInteger(string color, int expected)
    {
        // 「整数」の文言に対して、値が整数である表記（指数・末尾の .0）を拒否するかを確かめる。
        PutText("t", "blocks", "b.json", "{\"id\":\"t:b\",\"color\":" + color + "}");
        var r = Load();
        Assert.True(r.Blocks.TryIdOf("t:b", out var id), string.Join(" | ", r.Report.Warnings));
        Assert.Equal((byte)expected, r.Blocks.Get(id).Color.R);
    }

    // ---- 4. 先頭の BOM ----

    [Fact]
    public void Block_FileWithUtf8Bom_Loads()
    {
        PutBytes("t", "blocks", "b.json", WithBom("{\"id\":\"t:b\",\"color\":[1,2,3]}"));
        var r = Load();
        Assert.True(r.Blocks.TryIdOf("t:b", out _));
        Assert.Empty(r.Report.Warnings);
    }

    [Fact]
    public void Behavior_FileWithUtf8Bom_Loads()
    {
        PutBytes("t", "behaviors", "x.json", WithBom("{\"id\":\"t:x\",\"initial\":\"idle\",\"states\":{\"idle\":{\"transitions\":[]}}}"));
        var r = Load();
        Assert.True(r.Behaviors.TryGet("t:x", out _));
        Assert.Empty(r.Report.Warnings);
    }

    [Fact]
    public void Animation_FileWithUtf8Bom_Loads()
    {
        PutBytes("t", "animations", "a.json", WithBom("{\"id\":\"t:a\",\"duration\":0.2,\"loop\":false,\"keyframes\":[{\"time\":0.0,\"scale\":[1,1,1]},{\"time\":0.2,\"scale\":[1,1,1]}]}"));
        var r = Load();
        Assert.True(r.Animations.TryGet("t:a", out _));
        Assert.Empty(r.Report.Warnings);
    }

    [Fact]
    public void Block_DoubleBom_RejectedFromFile()
    {
        // 先頭の BOM 1 つだけ剥がす。2 つ目は本文に残り、JSON として不正になる。
        var doubled = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(WithBom("{\"id\":\"t:b\",\"color\":[1,2,3]}")).ToArray();
        PutBytes("t", "blocks", "b.json", doubled);
        var r = Load();
        Assert.False(r.Blocks.TryIdOf("t:b", out _));
        Assert.Contains(r.Report.Warnings, w => w.Contains("b.json"));
    }

    [Fact]
    public void Block_BomAfterWhitespace_RejectedFromFile()
    {
        // BOM は先頭のバイトだけ剥がす。空白の後ろの BOM は本文として残り、JSON として不正。
        var bytes = Encoding.UTF8.GetBytes(" ").Concat(WithBom("{\"id\":\"t:b\",\"color\":[1,2,3]}")).ToArray();
        PutBytes("t", "blocks", "b.json", bytes);
        var r = Load();
        Assert.False(r.Blocks.TryIdOf("t:b", out _));
        Assert.Contains(r.Report.Warnings, w => w.Contains("b.json"));
    }

    // ---- 5. ルートが JSON のオブジェクトでない（有効な JSON） ----

    [Theory]
    [InlineData("blocks", "[]")]
    [InlineData("blocks", "\"x\"")]
    [InlineData("blocks", "42")]
    [InlineData("blocks", "null")]
    [InlineData("blocks", "true")]
    [InlineData("items", "[]")]
    [InlineData("items", "\"x\"")]
    [InlineData("items", "null")]
    [InlineData("behaviors", "[]")]
    [InlineData("behaviors", "\"x\"")]
    [InlineData("behaviors", "null")]
    [InlineData("animations", "[]")]
    [InlineData("animations", "42")]
    [InlineData("animations", "null")]
    [InlineData("entities", "[]")]
    [InlineData("entities", "null")]
    [InlineData("biomes", "[]")]
    [InlineData("biomes", "null")]
    [InlineData("ores", "[]")]
    [InlineData("ores", "null")]
    [InlineData("worldgen", "[]")]
    [InlineData("worldgen", "\"x\"")]
    [InlineData("structures", "[]")]
    [InlineData("structures", "null")]
    public void TopLevelNotObject_RejectedWithWarningAndNoThrow(string sub, string root)
    {
        var file = PutText("t", sub, "f.json", root);
        var r = Load();
        Assert.Contains(r.Report.Warnings, w => w.Contains(file));
        // base:air だけが自動登録される（1 件）。それ以外は増えていないこと。
        Assert.Equal(1, r.Blocks.Count);
        Assert.Equal(0, r.Behaviors.Count);
        Assert.Equal(0, r.Animations.Count);
    }

    // ---- 6. 行動定義が参照する animation の名前（奇妙な文字） ----

    private static string Behavior(string animationJson) =>
        "{\"id\":\"t:x\",\"initial\":\"idle\",\"states\":{\"idle\":{\"animation\":" + animationJson + ",\"transitions\":[]}}}";

    private const string WaveAnimation =
        "{\"id\":\"t:wave\",\"duration\":0.2,\"loop\":false,\"keyframes\":[{\"time\":0.0,\"scale\":[1,1,1]},{\"time\":0.2,\"scale\":[1,1,1]}]}";

    [Theory]
    [InlineData("\"t:wave 1\"")]      // 空白
    [InlineData("\"t:wave/1\"")]      // スラッシュ
    [InlineData("\"../t:wave\"")]     // 相対パス風
    [InlineData("\"t:\"")]            // 名前が空
    [InlineData("\":wave\"")]         // 名前空間が空
    [InlineData("\"\"")]              // 空文字列
    [InlineData("\"t:Wave\"")]        // 大文字違い
    [InlineData("\"t:wave\\n\"")]     // 末尾の改行
    [InlineData("\"t:wave\\u0000\"")] // NUL
    [InlineData("\"t:wave.1\"")]      // 点
    public void Behavior_AnimationOddName_WarnsAndClearsAnimation(string animJson)
    {
        PutText("t", "animations", "a.json", WaveAnimation);
        PutText("t", "behaviors", "x.json", Behavior(animJson));
        var r = Load();
        Assert.True(r.Behaviors.TryGet("t:x", out var def));
        Assert.Null(def.States["idle"].Animation);
        Assert.Contains(r.Report.Warnings, w => w.Contains("animation が存在しないアニメーション"));
    }

    [Fact]
    public void Behavior_AnimationValidIdWithUnderscoreDigits_Resolves()
    {
        PutText("t", "animations", "a.json", WaveAnimation.Replace("t:wave", "t:wave_1"));
        PutText("t", "behaviors", "x.json", Behavior("\"t:wave_1\""));
        var r = Load();
        Assert.True(r.Behaviors.TryGet("t:x", out var def));
        Assert.Equal("t:wave_1", def.States["idle"].Animation);
        Assert.Empty(r.Report.Warnings);
    }

    [Fact]
    public void Animation_IdWithDash_RejectedSoBehaviorReferenceWarns()
    {
        PutText("t", "animations", "a.json", WaveAnimation.Replace("t:wave", "t:wave-1"));
        PutText("t", "behaviors", "x.json", Behavior("\"t:wave-1\""));
        var r = Load();
        Assert.False(r.Animations.TryGet("t:wave-1", out _));
        Assert.True(r.Behaviors.TryGet("t:x", out var def));
        Assert.Null(def.States["idle"].Animation);
    }

    [Fact]
    public void Behavior_AnimationNotString_RejectedFromFile()
    {
        PutText("t", "behaviors", "x.json", Behavior("5"));
        var r = Load();
        Assert.False(r.Behaviors.TryGet("t:x", out _));
        Assert.Contains(r.Report.Warnings, w => w.Contains("animation が文字列ではありません"));
    }
}
