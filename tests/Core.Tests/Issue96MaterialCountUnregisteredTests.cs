using SandBox.Core;
using SandBox.Core.Art;
using Xunit;

namespace Core.Tests;

public class Issue96MaterialCountUnregisteredTests : ModWorkerTempMod
{
    // ---- #96: 未登録 ID は SetBlock が拒否するので、材料数の表に空気として入る経路は無い（#34 の検査で解消済み）
    [Fact]
    public void Issue96_UnregisteredIdCannotBeWritten_SoMaterialCountNeverSeesIt()
    {
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (w, _) = StructureTestKit.NewWorld(blocks, behaviors, (0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => w.SetBlock(new WorldPos(1, 5, 1), 999));

        var r = MaterialCount.Count(w, new WorldPos(1, 5, 1), new WorldPos(1, 5, 1));

        Assert.Equal(MaterialReason.Ok, r.Reason);
        Assert.Equal(0, r.Total);
        Assert.Empty(r.Entries);
    }
}
