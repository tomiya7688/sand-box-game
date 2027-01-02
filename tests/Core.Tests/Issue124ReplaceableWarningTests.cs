using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

public class Issue124ReplaceableWarningTests : ModWorkerTempMod
{
    // ---- #124: 構造物の replaceable に未登録の名前を入れたら警告する（読み込みは Ok のまま）
    [Theory]
    [InlineData("base:nope")]
    [InlineData("")]
    public void Issue124_ReplaceableUnregisteredName_IsOkWithWarning(string name)
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(1, 2, 3)));
        var json = "{\"format\":1,\"name\":\"x\",\"size\":[1,1,1],\"palette\":[\"base:stone\"],\"cells\":[{\"p\":[0,0,0],\"b\":0}],\"replaceable\":[\"" + name + "\"]}";
        var r = StructureTemplateJson.Parse(json, reg);
        Assert.Equal(StructureParseKind.Ok, r.Kind);
        Assert.Contains(r.Warnings, w => w.Contains("\"" + name + "\""));
    }
}
