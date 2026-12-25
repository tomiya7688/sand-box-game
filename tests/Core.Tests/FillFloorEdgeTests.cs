using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// fill / replace の境界（底をまたぐ箱、角の順序、同じ ID への置換）を確かめる。
/// 底の基本的な保護は WorldFloorTests が見ているので、ここでは重ねない。
/// </summary>
public class FillFloorEdgeTests
{
    private static readonly Color32 Gray = new(128, 128, 128);

    private sealed class Setup
    {
        public World World { get; }
        public ushort Stone { get; }
        public ushort Dirt { get; }
        public ushort SlabBlock { get; }

        public Setup()
        {
            var registry = new BlockRegistry();
            Stone = registry.Register(new BlockDefinition("test:stone", true, Gray));
            Dirt = registry.Register(new BlockDefinition("test:dirt", true, Gray));
            var shape = new BlockShape("slab", true, new Box(new Vec3(0, 0, 0), new Vec3(1, 1, 1)), Array.Empty<ShapeArm>());
            SlabBlock = registry.Register(new BlockDefinition("test:facing", true, Gray, Shape: shape, Movable: false));
            World = new World(registry);
            World.AddChunk(new Chunk(new ChunkPos(0, 0)));
        }
    }

    // ---- 底をまたぐ fill（y = 0 と y = 1） ----

    [Fact]
    public void Fill_StraddlingFloor_KeepsOccupiedY0AndChangesY1()
    {
        var s = new Setup();
        // y=0 の x=0 と x=2 は石（固定）、x=1 は空気。y=1 は全部空気。
        s.World.SetBlock(new WorldPos(0, 0, 0), s.Stone);
        s.World.SetBlock(new WorldPos(2, 0, 0), s.Stone);
        s.World.ProtectFloor = true;

        var result = FillOperation.Fill(s.World, new WorldPos(0, 0, 0), new WorldPos(2, 1, 0), FillMode.Replace, s.Dirt);

        Assert.Equal(FillReason.Ok, result.Reason);
        // 変わったのは、y=0 の空気の x=1 と、y=1 の 3 セル。
        Assert.Equal(4, result.ChangedCount);
        Assert.Equal(s.Stone, s.World.GetBlock(new WorldPos(0, 0, 0)));
        Assert.Equal(s.Stone, s.World.GetBlock(new WorldPos(2, 0, 0)));
        Assert.Equal(s.Dirt, s.World.GetBlock(new WorldPos(1, 0, 0)));
        for (int x = 0; x <= 2; x++)
            Assert.Equal(s.Dirt, s.World.GetBlock(new WorldPos(x, 1, 0)));
    }

    [Fact]
    public void Fill_HollowStraddlingFloor_LeavesStoneY0Unchanged()
    {
        var s = new Setup();
        // 3×2×3 の箱。y=0 は全部石（固定）、y=1 は空気。
        for (int x = 0; x <= 2; x++)
        for (int z = 0; z <= 2; z++)
            s.World.SetBlock(new WorldPos(x, 0, z), s.Stone);
        s.World.ProtectFloor = true;

        var result = FillOperation.Fill(s.World, new WorldPos(0, 0, 0), new WorldPos(2, 1, 2), FillMode.Hollow, s.Dirt);

        Assert.Equal(FillReason.Ok, result.Reason);
        // 外周の面は、y=0 の 9 セル（底の面。石で固定のため変わらない）と、y=1 の 9 セル（上の面）。
        // 変わるのは y=1 の 9 セルだけ。
        Assert.Equal(9, result.ChangedCount);
        for (int x = 0; x <= 2; x++)
        for (int z = 0; z <= 2; z++)
        {
            Assert.Equal(s.Stone, s.World.GetBlock(new WorldPos(x, 0, z)));
            Assert.Equal(s.Dirt, s.World.GetBlock(new WorldPos(x, 1, z)));
        }
    }

    [Fact]
    public void ReplaceBlocks_StraddlingFloor_ChangesOnlyY1Matches()
    {
        var s = new Setup();
        // y=0 は石（固定）、y=1 は石。置換で石→土にすると、y=1 だけが変わる。
        for (int x = 0; x <= 1; x++)
        {
            s.World.SetBlock(new WorldPos(x, 0, 0), s.Stone);
            s.World.SetBlock(new WorldPos(x, 1, 0), s.Stone);
        }
        s.World.ProtectFloor = true;

        var result = FillOperation.ReplaceBlocks(s.World, new WorldPos(0, 0, 0), new WorldPos(1, 1, 0), s.Stone, s.Dirt);

        Assert.Equal(FillReason.Ok, result.Reason);
        Assert.Equal(2, result.ChangedCount);
        Assert.Equal(s.Stone, s.World.GetBlock(new WorldPos(0, 0, 0)));
        Assert.Equal(s.Stone, s.World.GetBlock(new WorldPos(1, 0, 0)));
        Assert.Equal(s.Dirt, s.World.GetBlock(new WorldPos(0, 1, 0)));
        Assert.Equal(s.Dirt, s.World.GetBlock(new WorldPos(1, 1, 0)));
    }

    // ---- from > to（角の順序） ----

    [Fact]
    public void Fill_FromGreaterThanTo_OnOneAxis_FillsSameCellsAsAscending()
    {
        var asc = new Setup();
        var desc = new Setup();

        var ra = FillOperation.Fill(asc.World, new WorldPos(1, 0, 0), new WorldPos(3, 0, 0), FillMode.Replace, asc.Stone);
        var rd = FillOperation.Fill(desc.World, new WorldPos(3, 0, 0), new WorldPos(1, 0, 0), FillMode.Replace, desc.Stone);

        // 座標の正規化（最小と最大）で箱を作るので、X が逆順でも同じ 3 セルを埋める。
        Assert.Equal(FillReason.Ok, rd.Reason);
        Assert.Equal(ra.ChangedCount, rd.ChangedCount);
        Assert.Equal(3, rd.ChangedCount);
        for (int x = 0; x <= 4; x++)
        {
            Assert.Equal(asc.World.GetBlock(new WorldPos(x, 0, 0)), desc.World.GetBlock(new WorldPos(x, 0, 0)));
        }
        Assert.Equal(0, desc.World.GetBlock(new WorldPos(0, 0, 0)));
        Assert.Equal(desc.Stone, desc.World.GetBlock(new WorldPos(1, 0, 0)));
        Assert.Equal(desc.Stone, desc.World.GetBlock(new WorldPos(3, 0, 0)));
        Assert.Equal(0, desc.World.GetBlock(new WorldPos(4, 0, 0)));
    }

    [Fact]
    public void Fill_FromGreaterThanTo_OnAllAxes_MatchesAscendingBox()
    {
        var asc = new Setup();
        var desc = new Setup();

        var ra = FillOperation.Fill(asc.World, new WorldPos(0, 0, 0), new WorldPos(2, 2, 2), FillMode.Hollow, asc.Stone);
        var rd = FillOperation.Fill(desc.World, new WorldPos(2, 2, 2), new WorldPos(0, 0, 0), FillMode.Hollow, desc.Stone);

        Assert.Equal(FillReason.Ok, rd.Reason);
        Assert.Equal(ra.ChangedCount, rd.ChangedCount);
        // 3×3×3 の殻は 27 - 1 = 26 セル。
        Assert.Equal(26, rd.ChangedCount);
        Assert.Equal(0, desc.World.GetBlock(new WorldPos(1, 1, 1)));
        Assert.Equal(desc.Stone, desc.World.GetBlock(new WorldPos(1, 2, 1)));
    }

    [Fact]
    public void ReplaceBlocks_FromGreaterThanTo_OnOneAxis_ReplacesSameCells()
    {
        var s = new Setup();
        for (int x = 0; x <= 3; x++)
            s.World.SetBlock(new WorldPos(x, 0, 0), s.Stone);

        // X が逆順（3 → 1）でも、1〜3 の石だけを土にする。
        var result = FillOperation.ReplaceBlocks(s.World, new WorldPos(3, 0, 0), new WorldPos(1, 0, 0), s.Stone, s.Dirt);

        Assert.Equal(FillReason.Ok, result.Reason);
        Assert.Equal(3, result.ChangedCount);
        Assert.Equal(s.Stone, s.World.GetBlock(new WorldPos(0, 0, 0)));
        Assert.Equal(s.Dirt, s.World.GetBlock(new WorldPos(1, 0, 0)));
        Assert.Equal(s.Dirt, s.World.GetBlock(new WorldPos(2, 0, 0)));
        Assert.Equal(s.Dirt, s.World.GetBlock(new WorldPos(3, 0, 0)));
    }

    // ---- 同じ ID への置換は状態を保つ ----

    [Fact]
    public void ReplaceBlocks_SameId_KeepsStoredFacingAndBehaviorState()
    {
        var s = new Setup();
        var p = new WorldPos(5, 0, 5);
        var state = new BlockBehaviorState("opening", 7, true, 9);
        s.World.SetBlock(p, s.SlabBlock, Facing.East);
        var chunk = s.World.GetChunk(new ChunkPos(0, 0))!;
        chunk.SetBehaviorState(p.LocalX, p.Y, p.LocalZ, state);

        var result = FillOperation.ReplaceBlocks(s.World, p, p, s.SlabBlock, s.SlabBlock);

        Assert.Equal(FillReason.Ok, result.Reason);
        Assert.Equal(0, result.ChangedCount);
        Assert.Equal(s.SlabBlock, s.World.GetBlock(p));
        Assert.Equal(Facing.East, s.World.GetFacing(p));
        Assert.Equal(state, chunk.GetBehaviorState(p.LocalX, p.Y, p.LocalZ));
    }

    [Fact]
    public void ReplaceBlocks_SameIdOverWholeBox_ChangesNothingAndKeepsFacing()
    {
        var s = new Setup();
        var a = new WorldPos(2, 0, 2);
        var b = new WorldPos(3, 0, 2);
        s.World.SetBlock(a, s.SlabBlock, Facing.South);
        s.World.SetBlock(b, s.SlabBlock, Facing.West);

        var result = FillOperation.ReplaceBlocks(s.World, a, b, s.SlabBlock, s.SlabBlock);

        Assert.Equal(0, result.ChangedCount);
        Assert.Equal(Facing.South, s.World.GetFacing(a));
        Assert.Equal(Facing.West, s.World.GetFacing(b));
    }
}
