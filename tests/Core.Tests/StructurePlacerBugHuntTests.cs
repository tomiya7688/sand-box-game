using SandBox.Core;
using Xunit;

namespace Core.Tests;

// バグ探し（範囲外の入力）。origin.X + cells[i].X が int の上限を越えて折り返す場合の確認。
public class StructurePlacerBugHuntTests
{
    [Fact]
    public void Place_OriginNearIntMax_RefusesWithoutWrapping()
    {
        // 3x1x3 の箱（全セル石）。origin.X = int.MaxValue - 1 なので、x=2 のセルは折り返して int.MinValue 付近になる。
        var cells = new List<StructureCell>();
        for (var x = 0; x < 3; x++)
            for (var z = 0; z < 3; z++)
                cells.Add(new StructureCell(x, 0, z, "base:stone", null));
        Assert.True(StructureTemplate.TryCreate("wrap", new StructureSize(3, 1, 3), cells, null, out var t, out var error), error);

        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        // origin 側のチャンク（x = int.MaxValue - 1, int.MaxValue を含む）と、折り返し先のチャンク（x = int.MinValue, int.MinValue + 1 を含む）の両方を読み込む。
        // どちらも読込済みにしておけば、ChunkNotLoaded で拒否されることなく溢れの経路まで届く。
        var (w, _) = StructureTestKit.NewWorld(blocks, behaviors,
            (134217727, 0),   // int.MaxValue / 16（origin 側）
            (-134217728, 0)); // int.MinValue / 16（折り返し先）

        var origin = new WorldPos(int.MaxValue - 1, 10, 4);
        var r = StructurePlacer.Place(w, t!, 0, origin);

        // 拒否の理由が溢れ由来であること（未読込ではないこと）を確かめる。
        Assert.NotEqual(PlaceReason.ChunkNotLoaded, r.Reason);
        Assert.False(r.IsOk, $"折り返しで置けてしまった: Reason={r.Reason}, PlacedCount={r.PlacedCount}");
        // 折り返した座標（負の X）のどこにも書かれていないこと。
        for (var x = int.MinValue; x <= int.MinValue + 1; x++)
            for (var z = 4; z <= 6; z++)
                Assert.Equal((ushort)0, w.GetBlock(new WorldPos(x, 10, z)));
        Assert.False(w.LoadedChunks.Any(c => c.SaveDirty || c.MeshDirty));
    }
}
