using System.Text;
using System.Text.Json;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class StructureTemplateJsonTests
{
    // 基準の JSON。テストは V.Replace(old, new) で壊す。
    private const string V =
        """{"format":1,"name":"hut","size":[3,2,3],"palette":["base:stone","base:stairs","base:glass_pane"],"cells":[{"p":[0,0,0],"b":0},{"p":[1,1,0],"b":1,"f":"south"},{"p":[0,1,1],"b":2}]}""";

    private static BlockRegistry MakeRegistry()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        reg.Register(new BlockDefinition("base:stairs", true, new Color32(128, 96, 64), null,
            new BlockShape("stairs", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>())));
        reg.Register(new BlockDefinition("base:glass_pane", true, new Color32(200, 220, 255)));
        return reg;
    }

    private static StructureParseResult ParseV(string json) => StructureTemplateJson.Parse(json, MakeRegistry());

    private static StructureTemplate ParseOk(string json)
    {
        var r = ParseV(json);
        Assert.Equal(StructureParseKind.Ok, r.Kind);
        return r.Template!;
    }

    [Fact]
    public void Parse_ValidTemplate_ReadsAllFields()
    {
        var r = ParseV(V);

        Assert.Equal(StructureParseKind.Ok, r.Kind);
        Assert.NotNull(r.Template);
        Assert.Equal("hut", r.Template!.Name);
        Assert.Equal(new StructureSize(3, 2, 3), r.Template.Size);
        Assert.Equal(3, r.Template.Cells.Count);
        var stairs = r.Template.Cells.Single(c => c.Block == "base:stairs");
        Assert.Equal(Facing.South, stairs.Facing);
    }

    [Fact]
    public void Parse_NameIsOptional()
    {
        var json = V.Replace("\"name\":\"hut\",", "");

        var r = ParseV(json);

        Assert.Equal(StructureParseKind.Ok, r.Kind);
        Assert.Null(r.Template!.Name);
    }

    [Fact]
    public void Parse_FacingOmittedOnFacingShape_DefaultsNorth()
    {
        var json = V.Replace(",\"f\":\"south\"", "");

        var r = ParseV(json);

        Assert.Equal(StructureParseKind.Ok, r.Kind);
        Assert.Equal(Facing.North, r.Template!.Cells.Single(c => c.Block == "base:stairs").Facing);
    }

    [Fact]
    public void Parse_FacingOnNonFacingBlock_IsDroppedWithWarning()
    {
        var json = V.Replace("{\"p\":[0,0,0],\"b\":0}", "{\"p\":[0,0,0],\"b\":0,\"f\":\"east\"}");

        var r = ParseV(json);

        Assert.Equal(StructureParseKind.Ok, r.Kind);
        Assert.Null(r.Template!.Cells.Single(c => c.Block == "base:stone").Facing);
        Assert.Single(r.Warnings);
    }

    [Fact]
    public void Parse_ReplaceableList_IsRead()
    {
        var json = V.Replace("\"cells\":", "\"replaceable\":[\"base:stone\"],\"cells\":");

        var r = ParseV(json);

        Assert.Equal(StructureParseKind.Ok, r.Kind);
        Assert.Contains("base:stone", r.Template!.Replaceable);
    }

    [Fact]
    public void Parse_ReplaceableNotStringArray_IsCorrupt()
    {
        var json = V.Replace("\"cells\":", "\"replaceable\":[1],\"cells\":");

        var r = ParseV(json);

        Assert.Equal(StructureParseKind.Corrupt, r.Kind);
    }

    // old が null のときは全体を new に置き換える。
    [Theory]
    [InlineData(null, "not json")]
    [InlineData(null, "[]")]
    [InlineData(@"""format"":1,", "")]
    [InlineData(@"""format"":1", @"""format"":""1""")]
    [InlineData(@"""size"":[3,2,3],", "")]
    [InlineData(@"[3,2,3]", "[3,2]")]
    [InlineData(@"[3,2,3]", @"[3,""2"",3]")]
    [InlineData(@"[3,2,3]", "[3,0,3]")]
    [InlineData(@"[3,2,3]", "[33,2,3]")]
    [InlineData(@"""base:stone"",""base:stairs""", @"""base:stone"",""base:stone""")]
    [InlineData(@"""base:glass_pane""", @"""base:air""")]
    [InlineData(@"""base:glass_pane""", "7")]
    [InlineData(@"""p"":[1,1,0]", @"""p"":[1,2,0]")]
    [InlineData(@"""p"":[1,1,0]", @"""p"":[0,0,0]")]
    [InlineData(@"""b"":2", @"""b"":3")]
    [InlineData(@"""b"":2", @"""b"":""2""")]
    [InlineData(@"""f"":""south""", @"""f"":""up""")]
    [InlineData(@"""f"":""south""", @"""f"":1")]
    [InlineData(@"{""p"":[0,1,1],""b"":2}", @"{""b"":2}")]
    [InlineData(@"[{""p"":[0,0,0],""b"":0},{""p"":[1,1,0],""b"":1,""f"":""south""},{""p"":[0,1,1],""b"":2}]", "[]")]
    public void Parse_StructureInvalid_IsCorrupt(string? old, string replacement)
    {
        var json = old is null ? replacement : V.Replace(old, replacement);
        Assert.NotEqual(V, json);

        var r = ParseV(json);

        Assert.Equal(StructureParseKind.Corrupt, r.Kind);
        Assert.Null(r.Template);
        Assert.False(string.IsNullOrEmpty(r.Error));
    }

    [Fact]
    public void Parse_UnknownFormat_IsUnresolved()
    {
        var json = V.Replace("\"format\":1", "\"format\":2");

        var r = ParseV(json);

        Assert.Equal(StructureParseKind.Unresolved, r.Kind);
    }

    [Fact]
    public void Parse_UnknownBlockName_IsUnresolved()
    {
        var json = V.Replace("base:glass_pane", "base:nope");

        var r = ParseV(json);

        Assert.Equal(StructureParseKind.Unresolved, r.Kind);
        Assert.Contains("base:nope", r.Error);
    }

    [Fact]
    public void Parse_UnknownTopLevelKey_IsUnresolved()
    {
        var json = V.Replace("\"cells\":", "\"replacable\":[],\"cells\":");

        var r = ParseV(json);

        Assert.Equal(StructureParseKind.Unresolved, r.Kind);
        Assert.Contains("replacable", r.Error);
    }

    [Fact]
    public void Parse_UnknownCellKey_IsUnresolved()
    {
        var json = V.Replace("\"b\":0}", "\"b\":0,\"x\":1}");

        var r = ParseV(json);

        Assert.Equal(StructureParseKind.Unresolved, r.Kind);
    }

    [Fact]
    public void Parse_TooManyCells_IsCorrupt()
    {
        var sb = new StringBuilder();
        sb.Append(@"{""format"":1,""size"":[32,16,32],""palette"":[""base:stone""],""cells"":[");
        for (var i = 0; i < 4097; i++)
        {
            if (i > 0) sb.Append(',');
            var x = i % 32;
            var z = (i / 32) % 32;
            var y = i / 1024;
            sb.Append($@"{{""p"":[{x},{y},{z}],""b"":0}}");
        }
        sb.Append("]}");

        var r = ParseV(sb.ToString());

        Assert.Equal(StructureParseKind.Corrupt, r.Kind);
    }

    [Fact]
    public void Parse_ErrorMessageHasJsonPath()
    {
        var json = V.Replace("\"p\":[1,1,0]", "\"p\":[1,2,0]");

        var r = ParseV(json);

        Assert.StartsWith("cells[1].p", r.Error);
    }

    [Fact]
    public void Serialize_WritesFormat1AndName()
    {
        var t = ParseOk(V);

        using var doc = JsonDocument.Parse(StructureTemplateJson.Serialize(t));
        var root = doc.RootElement;

        Assert.Equal(1, root.GetProperty("format").GetInt32());
        Assert.Equal("hut", root.GetProperty("name").GetString());
        Assert.Equal(3, root.GetProperty("size").GetArrayLength());
    }

    [Fact]
    public void Serialize_PaletteInFirstUseOrder()
    {
        // 順に並ぶと glass, stone, stairs。アルファベット順にはならない。
        var t = StructureTestKit.Box(2, 2, 2,
            new StructureCell(0, 0, 0, "base:glass_pane", null),
            new StructureCell(0, 0, 1, "base:stone", null),
            new StructureCell(0, 1, 0, "base:stairs", Facing.South));

        using var doc = JsonDocument.Parse(StructureTemplateJson.Serialize(t));
        var palette = doc.RootElement.GetProperty("palette").EnumerateArray().Select(e => e.GetString()).ToArray();

        Assert.Equal(new[] { "base:glass_pane", "base:stone", "base:stairs" }, palette);
        Assert.DoesNotContain("base:air", palette);
    }

    [Fact]
    public void Serialize_WritesFacingOnlyForFacingCells()
    {
        var t = ParseOk(V);

        using var doc = JsonDocument.Parse(StructureTemplateJson.Serialize(t));
        var cells = doc.RootElement.GetProperty("cells").EnumerateArray().ToArray();
        var palette = doc.RootElement.GetProperty("palette").EnumerateArray().Select(e => e.GetString()).ToArray();

        var stone = cells.Single(c => palette[c.GetProperty("b").GetInt32()] == "base:stone");
        Assert.False(stone.TryGetProperty("f", out _));
        var stairs = cells.Single(c => palette[c.GetProperty("b").GetInt32()] == "base:stairs");
        Assert.Equal("south", stairs.GetProperty("f").GetString());
    }

    // #176: 同じ JSON から作り直すだけでは、並べ替えの漏れを捕まえられない。入力のセルの順と replaceable の順を変えても同じ文字列になることを確かめる。
    [Fact]
    public void Serialize_IsDeterministic_RegardlessOfInputOrder()
    {
        const string reversed =
            """{"format":1,"name":"hut","size":[3,2,3],"replaceable":["base:stone","base:grass"],"palette":["base:stone","base:stairs","base:glass_pane"],"cells":[{"p":[0,1,1],"b":2},{"p":[1,1,0],"b":1,"f":"south"},{"p":[0,0,0],"b":0}]}""";
        const string sameOrder =
            """{"format":1,"name":"hut","size":[3,2,3],"replaceable":["base:grass","base:stone"],"palette":["base:stone","base:stairs","base:glass_pane"],"cells":[{"p":[0,0,0],"b":0},{"p":[1,1,0],"b":1,"f":"south"},{"p":[0,1,1],"b":2}]}""";

        var a = StructureTemplateJson.Serialize(ParseOk(reversed));
        var b = StructureTemplateJson.Serialize(ParseOk(sameOrder));

        Assert.Equal(a, b);
    }

    [Fact]
    public void Serialize_RoundTripsToSameTemplate()
    {
        var json = V.Replace("\"cells\":", "\"replaceable\":[\"base:stone\"],\"cells\":");
        var t = ParseOk(json);

        var r = StructureTemplateJson.Parse(StructureTemplateJson.Serialize(t), MakeRegistry());

        Assert.Equal(StructureParseKind.Ok, r.Kind);
        Assert.Equal(t.Size, r.Template!.Size);
        Assert.Equal(t.Cells, r.Template.Cells);
        Assert.True(t.Replaceable.SetEquals(r.Template.Replaceable));
        Assert.Equal(t.Name, r.Template.Name);
    }
}
