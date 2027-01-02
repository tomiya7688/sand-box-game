using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>任意キーの値が null のとき、省略と同じ扱いにしたうえで、読み込みレポートに警告を 1 件出すこと（Issue #60）。</summary>
public class NullKeyLoadWarningTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "nullkey_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    // 一時 mod に 1 ファイルを書いて読み込み、レポートを返す
    private LoadReport LoadTemp(string kind, string json)
    {
        var dir = Path.Combine(_tmp, "x", kind);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "a.json"), json);
        var report = new LoadReport();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report).LoadMods(_tmp);
        return report;
    }

    [Fact]
    public void ShapeFacingNull_ProducesExactlyOneWarning()
    {
        var report = LoadTemp("blocks",
            "{\"id\":\"x:b\",\"opaque\":false,\"color\":[1,2,3],\"shape\":{\"group\":\"g\",\"facing\":null," +
            "\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]}}}");

        var warning = Assert.Single(report.Warnings);
        Assert.Contains("facing", warning);
    }

    [Fact]
    public void BehaviorTransitionsNull_ProducesExactlyOneWarning()
    {
        var report = LoadTemp("behaviors",
            "{\"id\":\"x:b\",\"initial\":\"a\",\"states\":{\"a\":{\"transitions\":null}}}");

        var warning = Assert.Single(report.Warnings);
        Assert.Contains("transitions", warning);
    }

    private const string Block = "{\"id\":\"x:b\",\"color\":[1,2,3],";

    [Theory]
    [InlineData("liquid", Block + "\"liquid\":null}")]
    [InlineData("opaque", Block + "\"opaque\":null}")]
    [InlineData("behavior", Block + "\"behavior\":null}")]
    [InlineData("shape", Block + "\"shape\":null}")]
    [InlineData("texture", Block + "\"texture\":null}")]
    [InlineData("textures", Block + "\"textures\":null}")]
    [InlineData("textures.top", Block + "\"textures\":{\"top\":null,\"side\":\"grain\"}}")]
    [InlineData("movable", Block + "\"movable\":null}")]
    public void BlockKeyNull_ProducesExactlyOneWarning(string key, string json) => AssertOneWarning("blocks", json, key);

    private const string State = "{\"id\":\"x:b\",\"initial\":\"a\",\"states\":{\"a\":{";

    [Theory]
    [InlineData("animation", State + "\"animation\":null}}}")]
    [InlineData("signal", State + "\"signal\":null}}}")]
    [InlineData("fill", State + "\"on_enter\":[{\"push\":{\"dir\":\"up\",\"limit\":1,\"ticks\":1,\"fill\":null}}]}}}")]
    [InlineData("clear", State + "\"on_enter\":[{\"retract\":{\"dir\":\"up\",\"ticks\":1,\"clear\":null}}]}}}")]
    [InlineData("pull", State + "\"on_enter\":[{\"retract\":{\"dir\":\"up\",\"ticks\":1,\"pull\":null}}]}}}")]
    public void BehaviorKeyNull_ProducesExactlyOneWarning(string key, string json) => AssertOneWarning("behaviors", json, key);

    [Fact]
    public void ItemPlacesBlockNull_ProducesExactlyOneWarning() =>
        AssertOneWarning("items", "{\"id\":\"x:i\",\"places_block\":null}", "places_block");

    private const string Anim = "{\"id\":\"x:a\",\"duration\":1,";
    private const string Frames = "\"keyframes\":[{\"time\":0},{\"time\":1}]}";

    [Theory]
    [InlineData("loop", Anim + "\"loop\":null," + Frames)]
    [InlineData("pivot", Anim + "\"pivot\":null," + Frames)]
    [InlineData("ease", Anim + "\"keyframes\":[{\"time\":0,\"ease\":null},{\"time\":1}]}")]
    [InlineData("position", Anim + "\"keyframes\":[{\"time\":0,\"position\":null},{\"time\":1}]}")]
    [InlineData("rotation", Anim + "\"keyframes\":[{\"time\":0,\"rotation\":null},{\"time\":1}]}")]
    [InlineData("scale", Anim + "\"keyframes\":[{\"time\":0,\"scale\":null},{\"time\":1}]}")]
    public void AnimationKeyNull_ProducesExactlyOneWarning(string key, string json) => AssertOneWarning("animations", json, key);

    private const string Structure = "{\"format\":1,\"size\":[1,1,1],\"palette\":[\"x:s\"],\"cells\":[{\"p\":[0,0,0],\"b\":0}],";

    [Theory]
    [InlineData("name", Structure + "\"name\":null}")]
    [InlineData("replaceable", Structure + "\"replaceable\":null}")]
    public void StructureKeyNull_ProducesExactlyOneWarning(string key, string json)
    {
        WriteStructureBlock();
        AssertOneWarning("structures", json, key);
    }

    [Fact]
    public void StructureCellFacing_NullWarnsOnce_AbsentWarnsNever()
    {
        WriteStructureBlock();
        AssertNullOnceAbsentNever("structures",
            "{\"format\":1,\"size\":[1,1,1],\"palette\":[\"x:s\"],\"cells\":[{\"p\":[0,0,0],\"b\":0@}]}", ",\"f\":null", "cells[0].f");
    }

    // 構造物のパレットが参照するブロック
    private void WriteStructureBlock()
    {
        var blocks = Path.Combine(_tmp, "x", "blocks");
        Directory.CreateDirectory(blocks);
        File.WriteAllText(Path.Combine(blocks, "s.json"), "{\"id\":\"x:s\",\"color\":[1,2,3]}");
    }

    private const string Push = "\"push\":{\"dir\":\"up\",\"limit\":1,\"ticks\":1}";
    // pull を 1 にして、clear を省いても何もしない retract（#149 で警告する）にならないようにする。このテストは null のキーの警告だけを見る
    private const string Retract = "\"retract\":{\"dir\":\"up\",\"ticks\":1,\"pull\":1}";

    // json の @ を、null のキー（nullPart）か空文字に置き換えて読む
    [Theory]
    [InlineData("on_enter", State + "\"transitions\":[]@}}}", ",\"on_enter\":null")]
    [InlineData("push", State + "\"on_enter\":[{" + Retract + "@}]}}}", ",\"push\":null")]
    [InlineData("retract", State + "\"on_enter\":[{" + Push + "@}]}}}", ",\"retract\":null")]
    public void EffectKey_NullWarnsOnce_AbsentWarnsNever(string key, string json, string nullPart) =>
        AssertNullOnceAbsentNever("behaviors", json, nullPart, key);

    [Theory]
    [InlineData("timer")]
    [InlineData("signal_at_least")]
    [InlineData("player_interact")]
    [InlineData("all")]
    [InlineData("any")]
    [InlineData("not")]
    [InlineData("neighbor")]
    public void ConditionKey_NullWarnsOnce_AbsentWarnsNever(string key)
    {
        var present = key == "timer" ? "\"player_interact\":true" : "\"timer\":1";
        AssertNullOnceAbsentNever("behaviors",
            State + "\"transitions\":[{\"to\":\"a\",\"when\":{" + present + "@}}]}}}", $",\"{key}\":null", "when." + key);
    }

    [Theory]
    [InlineData("block", "\"state\":\"a\"")]
    [InlineData("state", "\"block\":\"base:air\"")]
    public void NeighborKey_NullWarnsOnce_AbsentWarnsNever(string key, string present) =>
        AssertNullOnceAbsentNever("behaviors",
            State + "\"transitions\":[{\"to\":\"a\",\"when\":{\"neighbor\":{\"dir\":\"up\"," + present + "@}}}]}}}",
            $",\"{key}\":null", "neighbor." + key);

    private const string Shape = Block + "\"opaque\":false,\"shape\":{\"group\":\"g\",\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]}";
    private const string Arm = Shape + ",\"arms\":[{\"min\":[0,0,0],\"max\":[1,1,1]";

    [Theory]
    [InlineData("shape.arms", Shape + "@}}", ",\"arms\":null")]
    [InlineData("shape.arms[0].when", Arm + "@}]}}", ",\"when\":null")]
    [InlineData("shape.arms[0].when.facing", Arm + ",\"when\":{\"neighbor_group\":\"g\",\"dir\":\"north\"@}}]}}", ",\"facing\":null")]
    public void ShapeKey_NullWarnsOnce_AbsentWarnsNever(string key, string json, string nullPart) =>
        AssertNullOnceAbsentNever("blocks", json, nullPart, key);

    private void AssertNullOnceAbsentNever(string kind, string json, string nullPart, string key)
    {
        Assert.Empty(LoadTemp(kind, json.Replace("@", "")).Warnings);
        AssertOneWarning(kind, json.Replace("@", nullPart), key + ":");
    }

    private void AssertOneWarning(string kind, string json, string key)
    {
        var warning = Assert.Single(LoadTemp(kind, json).Warnings);
        Assert.Contains(key, warning);
        Assert.Contains("null は省略と同じ扱いにします", warning);
    }
}
