using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #443: 保存のとき、辞書の名前に対になっていない（孤立した）サロゲートがあると、
// BinaryWriter.Write(string) が黙って U+FFFD に置き換えて書いてしまう。読み込み側は厳密（破損扱い）なので、
// 元の名前は戻らない。形式で表せない名前は、保存を拒否（ChunkNotSavableException）すること。
public class ChunkSaveLoneSurrogateNameTests
{
    [Fact]
    public void Serialize_BlockNameWithLoneSurrogate_IsRefused_NotSilentlyReplaced()
    {
        foreach (var name in new[] { "test:bad\uD800", "test:bad\uDC00", "test:\uDC00bad" })
        {
            var reg = new BlockRegistry();
            ushort id = reg.Register(new BlockDefinition(name, false, new Color32(130, 110, 80)));
            var chunk = new Chunk(new ChunkPos(0, 0));
            chunk.Set(1, 2, 3, id);

            Assert.Throws<ChunkNotSavableException>(() => new ChunkSerializer().Serialize(chunk, reg));
        }
    }
}
