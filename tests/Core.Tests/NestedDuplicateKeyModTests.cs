using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #409: 入れ子のオブジェクトに同じキーが 2 つあれば拒否する（後勝ちで黙って採用しない）。
// ルートの重複は別の扱い（警告して後の値を採用する #132）のまま変えない。
public class NestedDuplicateKeyModTests
{
    private static BlockRegistry MakeRegistry()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        return reg;
    }

    [Fact]
    public void NestedDuplicateKey_InAnimationKeyframe_IsRejected()
    {
        var json = "{\"id\":\"t:a\",\"duration\":1,\"keyframes\":[{\"time\":0,\"time\":0},{\"time\":1}]}";
        var def = AnimationJson.Parse(json, out var error);
        Assert.Null(def);
        Assert.Contains("キーが重複しています", error);
        Assert.Contains("keyframes[0]", error);
    }

    [Fact]
    public void RootDuplicateKey_InAnimation_StillWarnsAndIsAccepted()
    {
        var notes = new List<string>();
        var def = AnimationJson.Parse(
            "{\"id\":\"t:a\",\"duration\":1,\"duration\":2,\"keyframes\":[{\"time\":0},{\"time\":2}]}",
            out var error, notes);
        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.Contains(notes, n => n.Contains("キーが重複しています") && n.Contains("duration"));
    }

    [Fact]
    public void NestedDuplicateKey_InEntitySpawnLight_IsRejected()
    {
        var json = "{\"id\":\"t:e\",\"health\":10,\"speed\":1,\"spawn\":{\"light\":{\"min\":1,\"min\":2,\"max\":3}}}";
        var def = EntityJson.Parse(json, out var error);
        Assert.Null(def);
        Assert.Contains("キーが重複しています", error);
        Assert.Contains("spawn.light", error);
    }

    [Fact]
    public void NestedDuplicateKey_InStructureCell_IsRejected()
    {
        var json = "{\"format\":1,\"size\":[1,1,1],\"palette\":[\"base:stone\"],\"cells\":[{\"p\":[0,0,0],\"b\":0,\"b\":0}]}";
        var r = StructureTemplateJson.Parse(json, MakeRegistry());
        Assert.Null(r.Template);
        Assert.Contains("キーが重複しています", r.Error);
        Assert.Contains("cells[0]", r.Error);
    }

    [Fact]
    public void RootDuplicateKey_InStructure_IsNotRejectedByNestedCheck()
    {
        // ルートの重複は変えない（従来どおり後勝ちで読み込める）
        var json = "{\"format\":1,\"name\":\"a\",\"name\":\"b\",\"size\":[1,1,1],\"palette\":[\"base:stone\"],\"cells\":[{\"p\":[0,0,0],\"b\":0}]}";
        var r = StructureTemplateJson.Parse(json, MakeRegistry());
        Assert.NotNull(r.Template);
        Assert.Equal("", r.Error);
    }
}
