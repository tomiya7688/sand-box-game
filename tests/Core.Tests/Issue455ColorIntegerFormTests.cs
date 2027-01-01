using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

public class Issue455ColorIntegerFormTests : ModWorkerTempMod
{
    // ---- #455: 整数の欄は指数表記・小数点つきを拒否する（color も他の整数欄と同じ。判断は Ruling）
    [Theory]
    [InlineData("[1e2,0,0]")]
    [InlineData("[255.0,0,0]")]
    public void Issue455_ColorNonIntegerForm_IsRejectedWithClearMessage(string color)
    {
        var def = BlockJson.Parse("{\"id\":\"m:c\",\"color\":" + color + "}", out var error);
        Assert.Null(def);
        Assert.Contains("0〜255 の整数", error);
    }
}
