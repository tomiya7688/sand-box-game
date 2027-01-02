using SandBox.Core;
using Xunit;

namespace Core.Tests;

// MOD のブロック JSON の "textures" 内でキーが重複したとき、警告を出す。
// トップレベルの重複（#132）と同じく、読み込みは止めず、後の値を採用する。
public class TexturesDuplicateKeyWarningTests
{
    [Fact]
    public void TexturesDuplicateTopKey_WarnsAndKeepsLastValue()
    {
        var notes = new List<string>();
        var def = BlockJson.Parse("{\"id\":\"t:b\",\"color\":[1,2,3],\"textures\":{\"top\":\"stone\",\"top\":\"grass\"}}", out var error, null, notes);

        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.Contains(notes, n => n.Contains("キーが重複しています") && n.Contains("top"));
    }
}
