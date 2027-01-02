using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 未確認の項目を、Issue 本文に書かれた振る舞いどおりにテストで固定する。失敗は発見として残す（ここでは直さない）。
public class IssueGapTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "issuegap_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    // ---- #59: 構造物の設置は、Undo の 1 単位として取り消せる ----

    // 箱 (3,1,3)。全 9 セルが設置対象（石 8 + 階段 1）。
    private static StructureTemplate Hut()
    {
        var cells = new List<StructureCell>();
        for (var i = 0; i < 9; i++)
        {
            int x = i % 3, z = i / 3;
            cells.Add(x == 1 && z == 1
                ? new StructureCell(x, 0, z, "base:stairs", Facing.North)
                : new StructureCell(x, 0, z, "base:stone", null));
        }
        Assert.True(StructureTemplate.TryCreate("hut", new StructureSize(3, 1, 3), cells, null, out var t, out var e), e);
        return t!;
    }

    [Fact]
    public void Issue59_StructurePlacement_IsOneUndoStep_ThatRevertsEveryCell()
    {
        // 設置の経路は PlayerController の RecordUnit と同じ（journal.RunUnit で StructurePlacer.Place を囲む）
        var (blocks, behaviors, _) = StructureTestKit.LoadRealMods();
        var (world, _) = StructureTestKit.NewWorld(blocks, behaviors, (0, 0));
        var journal = new UndoJournal();
        world.Journal = journal;
        var template = Hut();
        var origin = new WorldPos(4, 10, 4);
        int startCount = journal.UnitCount;

        var placed = journal.RunUnit(world, "構造物を置く", () => StructurePlacer.Place(world, template, 0, origin), out var recorded);

        Assert.True(placed.IsOk);
        Assert.Equal(UndoEndResult.Kept, recorded);
        // 設置 1 回で履歴は 1 件だけ増える（セルごとに分かれない）
        Assert.Equal(startCount + 1, journal.UnitCount);
        foreach (var c in template.Cells)
            Assert.NotEqual(PlaceableSlots.AirId, world.GetBlock(new WorldPos(origin.X + c.X, origin.Y + c.Y, origin.Z + c.Z)));

        // Ctrl+Z は 1 回で、構造物の全セルを空気に戻す
        var outcome = journal.Undo(world);

        Assert.Equal(UndoStatus.Undone, outcome.Status);
        Assert.Equal(startCount, journal.UnitCount);
        foreach (var c in template.Cells)
            Assert.Equal(PlaceableSlots.AirId, world.GetBlock(new WorldPos(origin.X + c.X, origin.Y + c.Y, origin.Z + c.Z)));
    }

    // ---- #72 項目 3: when.neighbor_group の綴りの誤りは、黙って一度も出ないことにせず警告する ----

    [Fact]
    public void Issue72_MisspelledNeighborGroup_IsReportedAsWarning_NotSilentlyAccepted()
    {
        var dir = Path.Combine(_tmp, "t", "blocks");
        Directory.CreateDirectory(dir);
        // 腕の neighbor_group が "fense"（綴り違い）。登録されたどのブロックも group "fense" を持たない
        File.WriteAllText(Path.Combine(dir, "a.json"),
            "{\"id\":\"t:x\",\"opaque\":false,\"color\":[1,2,3],\"shape\":{" +
            "\"group\":\"fence\"," +
            "\"center\":{\"min\":[0.375,0,0.375],\"max\":[0.625,1,0.625]}," +
            "\"arms\":[{\"when\":{\"neighbor_group\":\"fense\",\"dir\":\"north\"}," +
            "\"min\":[0.4375,0,0],\"max\":[0.5625,1,0.375]}]}}");
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        new ModLoader(blocks, new ItemRegistry(), report).LoadMods(_tmp);

        // 綴りの誤りは警告として報告される（エラーなしで通らない）
        Assert.NotEmpty(report.Warnings);
        Assert.Contains(report.Warnings, w => w.Contains("fense"));
    }

    // ---- #73 項目 2: 未登録の名前で空気になったセルの動きの状態は、再保存しても残らない ----

    [Fact]
    public void Issue73_StateOnUnknownNamedCell_IsDroppedAndNotResaved()
    {
        // 保存時は t:ghost が登録されている。読み込み時は登録されていない（mod を外した後）
        var writer = new BlockRegistry();
        var ghost = writer.Register(new BlockDefinition("t:ghost", true, default));
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(2, 3, 4, ghost);
        int index = (3 * Chunk.SizeXZ + 4) * Chunk.SizeXZ + 2; // 読み込み時の添字と同じ（y, z, x の順）
        chunk.BehaviorStates[index] = new BlockBehaviorState("idle", 5, false, 0);
        var bytes = new ChunkSerializer().Serialize(chunk, writer);

        var readerWithoutMod = new BlockRegistry();
        var first = new ChunkSerializer().Deserialize(bytes, new ChunkPos(0, 0), readerWithoutMod);
        Assert.False(first.Corrupt);
        Assert.NotNull(first.Chunk);
        // 空気になったセルの状態は読み込みで捨てる
        Assert.False(first.Chunk!.BehaviorStates.ContainsKey(index));

        // 再保存しても、捨てた状態は書かれない
        var resaved = new ChunkSerializer().Serialize(first.Chunk!, readerWithoutMod);
        var second = new ChunkSerializer().Deserialize(resaved, new ChunkPos(0, 0), readerWithoutMod);
        Assert.False(second.Corrupt);
        Assert.NotNull(second.Chunk);
        Assert.False(second.Chunk!.BehaviorStates.ContainsKey(index));
        Assert.Empty(second.Chunk.BehaviorStates);
    }
}
