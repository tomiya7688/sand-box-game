using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class Issue237StructureOriginTests
{
    // ---- #237: 原点は箱の最小角 [0,0,0]。箱の外（負・箱の大きさ以上）のセルは読み込みで拒否する
    // 形式に origin の欄は無い。セルは箱の中の座標で、箱の最小角が原点になる。
    private const string Base =
        """{"format":1,"name":"hut","size":[3,2,3],"palette":["base:stone"],"cells":[{"p":[0,0,0],"b":0}]}""";

    private static BlockRegistry MakeRegistry()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(128, 128, 128)));
        return reg;
    }

    [Fact]
    public void Base_IsValid_SoTheRejectionsBelowAreTheOnlyCause()
    {
        var r = StructureTemplateJson.Parse(Base, MakeRegistry());
        Assert.Equal(StructureParseKind.Ok, r.Kind);
    }

    [Theory]
    [InlineData("[-1,0,0]")]
    [InlineData("[0,-1,0]")]
    [InlineData("[0,0,-1]")]
    [InlineData("[3,0,0]")]
    [InlineData("[0,2,0]")]
    [InlineData("[0,0,3]")]
    public void Parse_CellOutsideBox_IsCorrupt(string p)
    {
        var json = Base.Replace("[0,0,0]", p);
        Assert.NotEqual(Base, json);

        var r = StructureTemplateJson.Parse(json, MakeRegistry());

        Assert.Equal(StructureParseKind.Corrupt, r.Kind);
        Assert.Null(r.Template);
        Assert.False(string.IsNullOrEmpty(r.Error));
    }

    [Fact]
    public void TryCreate_CellAtNegativeOrigin_IsRejected()
    {
        var cells = new[] { new StructureCell(-1, 0, 0, "base:stone", null) };

        var ok = StructureTemplate.TryCreate(null, new StructureSize(3, 2, 3), cells, null, out var t, out var error);

        Assert.False(ok);
        Assert.Null(t);
        Assert.Contains("箱の外", error);
    }
}
