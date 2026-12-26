using System.Reflection;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 保存して読み直す往復で、値が失われたり変わったりしないかを確かめる境界の台本。
// 各テストの先頭コメントに PASS-confirmed（今の挙動で正しい）か FAIL-finding（失敗は発見。直していない）を書く。
public class SaveRoundTripEdgeHuntTests
{
    private const string Stone = "base:stone_item";
    private const string Dirt = "base:dirt_item";

    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbtest_hunt_" + Guid.NewGuid().ToString("N") + ".json");

    private static (BlockRegistry Reg, ushort[] Ids) RegistryWithAllIds()
    {
        // ID 0 は air。ID 65535 まで登録して、全 ID（0..65535）を実際に使えるようにする。
        var reg = new BlockRegistry();
        for (int i = 1; i <= ushort.MaxValue; i++)
            reg.Register(new BlockDefinition($"base:b{i}", true, default));
        var ids = new ushort[ushort.MaxValue + 1];
        for (int i = 0; i <= ushort.MaxValue; i++) ids[i] = (ushort)i;
        return (reg, ids);
    }

    private static void AssertSameCells(Chunk expected, Chunk actual)
    {
        for (int y = 0; y < Chunk.Height; y++)
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
            Assert.Equal(expected.Get(x, y, z), actual.Get(x, y, z));
    }

    // PASS-confirmed: 全セルが ID 65535 の chunk を保存して読み直すと、全セルが 65535 のまま。
    [Fact]
    public void EveryCellMaxBlockId_ReadsBackAllCellsSame()
    {
        var (reg, _) = RegistryWithAllIds();
        var chunk = new Chunk(new ChunkPos(4, -4));
        for (int y = 0; y < Chunk.Height; y++)
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
            chunk.Set(x, y, z, ushort.MaxValue);

        var ser = new ChunkSerializer();
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(4, -4), reg);

        Assert.False(result.Corrupt);
        AssertSameCells(chunk, result.Chunk!);
    }

    // PASS-confirmed: 65536 セル（= 全 ID の数）に、ID 0..65535 をちょうど 1 回ずつ置いても、全セルの ID が一致する。
    [Fact]
    public void EveryBlockIdOnce_ReadsBackAllCellsSame()
    {
        var (reg, ids) = RegistryWithAllIds();
        var chunk = new Chunk(new ChunkPos(-1, 7));
        int i = 0;
        for (int y = 0; y < Chunk.Height; y++)
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
            chunk.Set(x, y, z, ids[i++]);

        var ser = new ChunkSerializer();
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(-1, 7), reg);

        Assert.False(result.Corrupt);
        AssertSameCells(chunk, result.Chunk!);
    }

    // PASS-confirmed: 全セル ID 65535 の chunk は、保存→読込→保存でバイト列が一致する。
    [Fact]
    public void EveryCellMaxBlockId_SaveLoadSave_BytesMatch()
    {
        var (reg, _) = RegistryWithAllIds();
        var chunk = new Chunk(new ChunkPos(4, -4));
        for (int y = 0; y < Chunk.Height; y++)
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
            chunk.Set(x, y, z, ushort.MaxValue);

        var ser = new ChunkSerializer();
        var first = ser.Serialize(chunk, reg);
        var second = ser.Serialize(ser.Deserialize(first, new ChunkPos(4, -4), reg).Chunk!, reg);

        Assert.Equal(first, second);
    }

    // PASS-confirmed: 動きの状態・向き・ID 混在の chunk は、保存→読込→保存でバイト列が一致する。
    [Fact]
    public void MixedChunk_SaveLoadSave_BytesMatch()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var shape = new BlockShape("g", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());
        var door = reg.Register(new BlockDefinition("base:door", true, default) { Shape = shape });
        var chunk = new Chunk(new ChunkPos(1, 1));
        chunk.Set(0, 0, 0, stone);
        chunk.Set(15, 255, 15, stone);
        chunk.Set(3, 10, 4, door);
        chunk.SetFacing(3, 10, 4, Facing.West);
        chunk.SetBehaviorState(0, 0, 0, new BlockBehaviorState("idle", 5, false, 15));

        var ser = new ChunkSerializer();
        var first = ser.Serialize(chunk, reg);
        var second = ser.Serialize(ser.Deserialize(first, new ChunkPos(1, 1), reg).Chunk!, reg);

        Assert.Equal(first, second);
    }

    // FAIL-finding: 形を持つブロックに向きの行が無い chunk は、読込で North が入るため、再保存のバイト列が変わる。
    [Fact]
    public void FacingBlockWithoutFacingRow_SaveLoadSave_BytesMatch()
    {
        var reg = new BlockRegistry();
        var shape = new BlockShape("g", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());
        var door = reg.Register(new BlockDefinition("base:door", true, default) { Shape = shape });
        var chunk = new Chunk(new ChunkPos(2, 2));
        chunk.Set(2, 3, 2, door);

        var ser = new ChunkSerializer();
        var first = ser.Serialize(chunk, reg);
        var second = ser.Serialize(ser.Deserialize(first, new ChunkPos(2, 2), reg).Chunk!, reg);

        Assert.Equal(first, second);
    }

    // FAIL-finding: 保留中の操作（InteractPending = true）は、読込で捨てられる（Issue #441）ため、再保存のバイト列が変わる。
    [Fact]
    public void PendingInteract_SaveLoadSave_BytesMatch()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var chunk = new Chunk(new ChunkPos(3, 3));
        chunk.Set(1, 1, 1, stone);
        chunk.SetBehaviorState(1, 1, 1, new BlockBehaviorState("idle", 0, true, 0));

        var ser = new ChunkSerializer();
        var first = ser.Serialize(chunk, reg);
        var second = ser.Serialize(ser.Deserialize(first, new ChunkPos(3, 3), reg).Chunk!, reg);

        Assert.Equal(first, second);
    }

    // PASS-confirmed: 個数が int の上限（int.MaxValue）の持ち物の 1 項目は、保存して読み直しても同じ個数。
    [Fact]
    public void InventorySlotMaxCount_SaveLoad_KeepsCount()
    {
        var path = TempPath();
        try
        {
            var player = new PlayerState(new WorldPos(0, 0, 0));
            player.Add(Stone, int.MaxValue);
            Assert.Equal(int.MaxValue, player.Count(Stone));

            var info = new WorldInfo(1, 0, 0, 0, 0, Inventory: player.Inventory);
            Assert.True(WorldInfoStore.Save(path, info).Ok);
            var loaded = WorldInfoStore.Load(path);

            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            Assert.Equal(int.MaxValue, loaded.Info!.Inventory![Stone]);
        }
        finally { File.Delete(path); }
    }

    // PASS-confirmed: 個数 int.MaxValue の項目を保存→読込→保存したとき、world.json のバイト列が一致する。
    [Fact]
    public void InventorySlotMaxCount_SaveLoadSave_BytesMatch()
    {
        var path1 = TempPath();
        var path2 = TempPath();
        try
        {
            var player = new PlayerState(new WorldPos(0, 0, 0));
            player.Add(Dirt, int.MaxValue);
            var info = new WorldInfo(9, 1.5, 2.5, 3.5, 7, Inventory: player.Inventory);

            Assert.True(WorldInfoStore.Save(path1, info).Ok);
            var loaded = WorldInfoStore.Load(path1);
            Assert.True(WorldInfoStore.Save(path2, loaded.Info!).Ok);

            Assert.Equal(File.ReadAllBytes(path1), File.ReadAllBytes(path2));
        }
        finally
        {
            File.Delete(path1);
            File.Delete(path2);
        }
    }

    // PASS-confirmed: 60 コードポイント（改行 1 つを含む）の看板の文字は、検査で通る。
    [Fact]
    public void SignText_SixtyCodePointsWithLineBreak_Validates()
    {
        // 29 文字 + 改行 1 + 30 文字 = 60 コードポイント（改行も数える）
        var text = new string('あ', 29) + "\n" + new string('い', 30);

        Assert.Equal(60, text.EnumerateRunes().Count());
        Assert.True(SignText.Validate(text).Ok);
    }

    // FAIL-finding: 看板の文字を入れる欄（BlockBehaviorState.Text）が無いため、看板の文字は chunk に保存されない（設計の保存節は未実装）。
    [Fact]
    public void SignText_IsPersisted_BlockBehaviorStateHasTextField()
    {
        var textField = typeof(BlockBehaviorState).GetProperty("Text", BindingFlags.Public | BindingFlags.Instance);

        Assert.NotNull(textField);
    }

    // PASS-confirmed: world.json の任意項目（Generator / Inventory / GeneratorFingerprint / Health / Hunger）が null のとき、省略と同じく読める。
    [Fact]
    public void WorldJson_OptionalKeysNull_LoadsAsAbsent()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path,
                "{\"Seed\":42,\"PlayerX\":1,\"PlayerY\":2,\"PlayerZ\":3,\"TickCount\":100," +
                "\"Generator\":null,\"Inventory\":null,\"GeneratorFingerprint\":null,\"Health\":null,\"Hunger\":null}");

            var loaded = WorldInfoStore.Load(path);

            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            Assert.Equal(42, loaded.Info!.Seed);
            Assert.Null(loaded.Info.Generator);
            Assert.Null(loaded.Info.Inventory);
            Assert.Null(loaded.Info.GeneratorFingerprint);
            Assert.Null(loaded.Info.Health);
            Assert.Null(loaded.Info.Hunger);
            Assert.Empty(loaded.Warnings);
        }
        finally { File.Delete(path); }
    }

    // PASS-confirmed: 任意項目が null の world.json を読んで保存し、読み直しても値が変わらず、保存のバイト列も一致する。
    [Fact]
    public void WorldJson_OptionalKeysNull_SaveLoadSave_KeepsValuesAndBytes()
    {
        var src = TempPath();
        var path1 = TempPath();
        var path2 = TempPath();
        try
        {
            File.WriteAllText(src,
                "{\"Seed\":42,\"PlayerX\":1,\"PlayerY\":2,\"PlayerZ\":3,\"TickCount\":100," +
                "\"Generator\":null,\"Inventory\":null,\"GeneratorFingerprint\":null,\"Health\":null,\"Hunger\":null}");
            var loaded = WorldInfoStore.Load(src);
            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);

            Assert.True(WorldInfoStore.Save(path1, loaded.Info!).Ok);
            var reloaded = WorldInfoStore.Load(path1);
            Assert.Equal(WorldInfoLoadStatus.Ok, reloaded.Status);
            Assert.Equal(loaded.Info!.Seed, reloaded.Info!.Seed);
            Assert.Equal(loaded.Info.TickCount, reloaded.Info.TickCount);
            Assert.Equal(loaded.Info.PlayerX, reloaded.Info.PlayerX);
            Assert.Null(reloaded.Info.Generator);
            Assert.Null(reloaded.Info.Inventory);
            Assert.Null(reloaded.Info.Health);
            Assert.Null(reloaded.Info.Hunger);

            Assert.True(WorldInfoStore.Save(path2, reloaded.Info).Ok);
            Assert.Equal(File.ReadAllBytes(path1), File.ReadAllBytes(path2));
        }
        finally
        {
            File.Delete(src);
            File.Delete(path1);
            File.Delete(path2);
        }
    }

    // PASS-confirmed: Generator の null は文字列 "null" に変わらず、保存後も null として読める（JSON の null のまま書く）。
    [Fact]
    public void WorldJson_GeneratorNull_SaveKeepsNullNotString()
    {
        var src = TempPath();
        var dst = TempPath();
        try
        {
            File.WriteAllText(src,
                "{\"Seed\":42,\"PlayerX\":1,\"PlayerY\":2,\"PlayerZ\":3,\"TickCount\":100,\"Generator\":null}");
            var loaded = WorldInfoStore.Load(src);
            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);

            Assert.True(WorldInfoStore.Save(dst, loaded.Info!).Ok);
            var text = File.ReadAllText(dst);

            Assert.DoesNotContain("\"null\"", text);
            Assert.Null(WorldInfoStore.Load(dst).Info!.Generator);
        }
        finally
        {
            File.Delete(src);
            File.Delete(dst);
        }
    }
}
