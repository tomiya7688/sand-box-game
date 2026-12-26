using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #161・#163・#194（項目 1）: mod JSON のトップレベルで同じキーが 2 つあれば、後勝ちで黙って使わず拒否する。
// Issue #102: world.json の重複キーも読めないものとして扱う（欠損と同じ Unreadable）。
public class DuplicateKeyRejectTests
{
    // #161: BlockJson — 重複した movable は拒否する（ShapeJson と同じ扱い）
    [Fact]
    public void BlockJson_DuplicateMovableKey_IsRejected()
    {
        var def = BlockJson.Parse("{\"id\":\"t:b\",\"color\":[1,2,3],\"movable\":false,\"movable\":true}", out var error);

        Assert.Null(def);
        Assert.Contains("重複", error);
        Assert.Contains("movable", error);
    }

    // #161: BlockJson — 重複した color も拒否する
    [Fact]
    public void BlockJson_DuplicateColorKey_IsRejected()
    {
        var def = BlockJson.Parse("{\"id\":\"t:c\",\"color\":[1,2,3],\"color\":[4,5,6]}", out var error);

        Assert.Null(def);
        Assert.Contains("重複", error);
        Assert.Contains("color", error);
    }

    // #163: ItemJson — 重複した places_block は拒否する（null を後に書いても黙って消さない）
    [Fact]
    public void ItemJson_DuplicatePlacesBlockKey_IsRejected()
    {
        var raw = ItemJson.Parse("{\"id\":\"x:stick\",\"places_block\":\"base:stone\",\"places_block\":null}", out var error);

        Assert.Null(raw);
        Assert.Contains("重複", error);
        Assert.Contains("places_block", error);
    }

    // #163: ItemJson — 重複した id は拒否する
    [Fact]
    public void ItemJson_DuplicateIdKey_IsRejected()
    {
        var raw = ItemJson.Parse("{\"id\":\"x:a\",\"id\":\"x:b\"}", out var error);

        Assert.Null(raw);
        Assert.Contains("重複", error);
        Assert.Contains("id", error);
    }

    // #194（項目 1）: AnimationJson — 重複した duration は拒否する（JsonKeys.TryFindDuplicate を呼んでいなかった）
    [Fact]
    public void AnimationJson_DuplicateDurationKey_IsRejected()
    {
        var def = AnimationJson.Parse(
            "{\"id\":\"t:a\",\"duration\":1,\"duration\":2,\"keyframes\":[{\"time\":0},{\"time\":2}]}",
            out var error);

        Assert.Null(def);
        Assert.Contains("重複", error);
        Assert.Contains("duration", error);
    }

    // #194（項目 1）: AnimationJson — 重複した keyframes も、黙って前の配列を消さず拒否する
    [Fact]
    public void AnimationJson_DuplicateKeyframesKey_IsRejected()
    {
        var def = AnimationJson.Parse(
            "{\"id\":\"t:a\",\"duration\":1,\"keyframes\":[{\"time\":0},{\"time\":1}],\"keyframes\":[{\"time\":0},{\"time\":1}]}",
            out var error);

        Assert.Null(def);
        Assert.Contains("重複", error);
        Assert.Contains("keyframes", error);
    }

    // #102: world.json の重複 Seed は Unreadable（既に通る。回帰防止として同じ入力を固定する）
    [Fact]
    public void WorldInfo_DuplicateSeedKey_IsUnreadable()
    {
        var path = Path.Combine(Path.GetTempPath(), "sbtest_dup_" + Guid.NewGuid() + ".json");
        try
        {
            File.WriteAllText(path, "{\"Seed\":1,\"Seed\":2,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0}");
            var r = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
            Assert.Null(r.Info);
        }
        finally { File.Delete(path); }
    }
}
