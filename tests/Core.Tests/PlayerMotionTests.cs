using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>歩行・重力・ジャンプ・当たり判定（#283）。実 mods/base の形を使う。床は y=9 のマス（上面 y=10）。</summary>
public class PlayerMotionTests
{
    private const float Eye = 1.62f;

    private sealed class Room
    {
        public readonly BlockRegistry Blocks = new();
        public readonly AnimationRegistry Animations = new();
        public readonly World World;
        public readonly PlayerMotion Motion = new();
        public readonly MovementKeys Keys = new();
        public BlockCollision Collision;
        public Vec3 Position = new(8.5f, 10 + Eye, 8.5f);

        public Room()
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(root!.FullName, "project.godot"))) root = root.Parent;
            var report = new LoadReport();
            new ModLoader(Blocks, new ItemRegistry(), report, new BehaviorRegistry(), Animations).LoadMods(Path.Combine(root.FullName, "mods"));
            Assert.Empty(report.Warnings);
            World = new World(Blocks);
            for (int cx = -1; cx <= 1; cx++)
            for (int cz = -1; cz <= 1; cz++)
                World.AddChunk(new Chunk(new ChunkPos(cx, cz)));
            for (int x = -16; x < 32; x++)
            for (int z = -16; z < 32; z++)
                Set(x, 9, z, "base:stone");
            Collision = new BlockCollision(World);
        }

        public void Set(int x, int y, int z, string name, Facing facing = Facing.North) =>
            World.SetBlock(new WorldPos(x, y, z), Blocks.IdOf(name), facing);

        /// <summary>yaw 0（北 = -Z を向く）で seconds 秒進める。</summary>
        public void Run(double seconds, double frame = 1.0 / 60)
        {
            for (double t = 0; t < seconds - 1e-9; t += frame)
                Position = Motion.Update(Collision, Position, Math.Min(frame, seconds - t), 0f, Keys);
        }

        public float Feet => Position.Y - Eye;
        public void Hold(MoveKey key, bool down = true)
        {
            Keys.Set(key, down);
            if (down) Motion.Press(key);
        }
    }

    [Fact]
    public void Falls_to_the_floor_and_stays()
    {
        var r = new Room { Position = new Vec3(8.5f, 15, 8.5f) };
        r.Run(3);
        Assert.Equal(10f, r.Feet, 3);
        Assert.True(r.Motion.OnGround);
    }

    [Theory]
    [InlineData(false, 4.317f)]
    [InlineData(true, 5.612f)]
    public void Walk_and_sprint_speed(bool sprint, float speed)
    {
        var r = new Room();
        r.Run(0.5);
        r.Hold(MoveKey.Forward);
        if (sprint) r.Hold(MoveKey.Sprint);
        var z = r.Position.Z;
        r.Run(2);
        Assert.InRange(z - r.Position.Z, speed * 2 - 0.3f, speed * 2 + 0.05f);
    }

    [Fact]
    public void Sprint_needs_hunger_and_can_start_by_double_tap()
    {
        var r = new Room();
        r.Hold(MoveKey.Forward); r.Keys.Set(MoveKey.Forward, false); r.Hold(MoveKey.Forward);
        var z = r.Position.Z;
        r.Run(1);
        Assert.True(z - r.Position.Z > 5f);
        z = r.Position.Z;
        for (int i = 0; i < 60; i++) r.Position = r.Motion.Update(r.Collision, r.Position, 1.0 / 60, 0f, r.Keys, canSprint: false);
        Assert.InRange(z - r.Position.Z, 4f, 4.6f);
    }

    [Fact]
    public void Jump_height_is_about_1_25_and_quick_tap_jumps()
    {
        var r = new Room();
        r.Run(0.5);
        r.Hold(MoveKey.Up);
        r.Keys.Set(MoveKey.Up, false); // 1 フレームより短い押下
        float top = 0;
        for (int i = 0; i < 60; i++) { r.Run(1.0 / 60); top = Math.Max(top, r.Feet); }
        Assert.InRange(top - 10f, 1.2f, 1.26f);
        Assert.Equal(10f, r.Feet, 3);
    }

    [Fact]
    public void Wall_stops_the_body_and_large_delta_does_not_tunnel()
    {
        var r = new Room();
        for (int x = 6; x <= 10; x++)
        for (int y = 10; y <= 12; y++)
            r.Set(x, y, 5, "base:stone");
        r.Hold(MoveKey.Forward);
        r.Run(3, frame: 1.5);
        Assert.Equal(6.3f, r.Position.Z, 3); // 壁の面 z=6 + 半幅 0.3
        r.Motion.Flying = true;
        r.Hold(MoveKey.Sprint);
        r.Run(5, frame: 5);
        Assert.Equal(6.3f, r.Position.Z, 3);
    }

    [Fact]
    public void Full_block_needs_a_jump_but_slab_and_stairs_are_stepped_up()
    {
        var r = new Room();
        r.Set(8, 10, 6, "base:stone");
        r.Hold(MoveKey.Forward);
        r.Run(1.5);
        Assert.Equal(10f, r.Feet, 3);
        Assert.Equal(7.3f, r.Position.Z, 3);

        var s = new Room();
        s.Set(8, 10, 7, "base:slab");
        // 向き North の階段は、上の段が -Z 側（+Z 側の手前が低い）
        s.Set(8, 10, 6, "base:stairs", Facing.North);
        s.Set(8, 10, 5, "base:stone");
        s.Hold(MoveKey.Forward);
        s.Run(0.7);
        Assert.Equal(11f, s.Feet, 3);
        Assert.True(s.Position.Z < 6f);
    }

    [Fact]
    public void Fence_cannot_be_jumped_over_but_torch_is_passable()
    {
        var r = new Room();
        for (int x = 5; x <= 11; x++) r.Set(x, 10, 6, "base:fence");
        r.Set(8, 10, 7, "base:torch");
        r.Hold(MoveKey.Forward);
        r.Hold(MoveKey.Up);
        r.Run(3);
        Assert.True(r.Position.Z > 6.6f, r.Position.ToString());
    }

    [Fact]
    public void Glass_pane_blocks_only_where_it_is()
    {
        var r = new Room();
        r.Set(8, 10, 6, "base:glass_pane");
        r.Hold(MoveKey.Forward);
        r.Run(1.5);
        Assert.Equal(6.5625f + 0.3f, r.Position.Z, 3);
    }

    [Fact]
    public void Closed_door_blocks_and_open_pose_moves_the_panel_aside()
    {
        var closed = new Room();
        closed.Set(8, 10, 6, "base:door");
        closed.Hold(MoveKey.Forward);
        closed.Run(2);
        Assert.Equal(7.3f, closed.Position.Z, 3);

        var open = new Room();
        open.Set(8, 10, 6, "base:door");
        Assert.True(open.Animations.TryGet("base:door_held", out var held));
        open.Collision = new BlockCollision(open.World, p => p == new WorldPos(8, 10, 6) ? (held!, 0f) : null);
        open.Position = new Vec3(8.6f, 10 + Eye, 8.5f);
        open.Hold(MoveKey.Forward);
        open.Run(2);
        Assert.True(open.Position.Z < 5f, open.Position.ToString());
    }

    [Fact]
    public void Ladder_is_climbed_and_descends_slowly()
    {
        var r = new Room();
        for (int y = 10; y <= 13; y++)
        {
            for (int z = 0; z <= 5; z++) r.Set(8, y, z, "base:stone");
            r.Set(8, y, 6, "base:ladder"); // 北向き = 板は -Z 側（壁側）
        }
        r.Position = new Vec3(8.5f, 10 + Eye, 7.5f);
        r.Hold(MoveKey.Forward);
        r.Run(1);
        Assert.InRange(r.Feet, 10.8f, 13f);
        r.Keys.Set(MoveKey.Forward, false);
        var y0 = r.Feet;
        r.Run(0.5);
        Assert.InRange(y0 - r.Feet, 0.5f, 1.6f); // 落下は毎秒 3 ブロックまで
        r.Keys.Set(MoveKey.Down, true);
        y0 = r.Feet;
        r.Run(0.5);
        Assert.InRange(r.Feet, y0 - 0.2f, y0 + 0.01f);
        r.Keys.Set(MoveKey.Down, false);
        r.Hold(MoveKey.Forward);
        r.Run(2);
        Assert.Equal(14f, r.Feet, 3); // 上まで上って壁の上に立つ
    }

    [Fact]
    public void Double_tap_jump_toggles_flight_and_landing_ends_it()
    {
        var r = new Room();
        r.Run(0.5);
        r.Hold(MoveKey.Up); r.Keys.Set(MoveKey.Up, false);
        r.Run(0.1);
        r.Hold(MoveKey.Up);
        Assert.True(r.Motion.Flying);
        r.Run(1);
        Assert.True(r.Feet > 15f);
        r.Keys.Set(MoveKey.Up, false);
        r.Run(0.1); // 補間の遅れ（1 刻み）を待つ
        var y = r.Feet;
        r.Run(1);
        Assert.Equal(y, r.Feet, 3); // 飛行中は落ちない
        r.Keys.Set(MoveKey.Down, true);
        r.Run(2);
        Assert.False(r.Motion.Flying);
        Assert.Equal(10f, r.Feet, 3);
    }

    [Fact]
    public void Slow_double_press_does_not_fly()
    {
        var r = new Room();
        r.Hold(MoveKey.Up); r.Keys.Set(MoveKey.Up, false);
        r.Run(1);
        r.Hold(MoveKey.Up);
        Assert.False(r.Motion.Flying);
    }

    [Fact]
    public void Flying_speed_is_horizontal()
    {
        var r = new Room { Position = new Vec3(8.5f, 20, 25.5f) };
        r.Motion.Flying = true;
        r.Hold(MoveKey.Forward);
        r.Run(2);
        Assert.Equal(20f, r.Position.Y, 3);
        Assert.InRange(25.5f - r.Position.Z, 21f, 21.9f);
    }

    [Fact]
    public void Does_not_move_while_the_world_is_not_loaded()
    {
        var blocks = new BlockRegistry();
        var motion = new PlayerMotion();
        var start = new Vec3(8.5f, 30, 8.5f);
        var p = motion.Update(new BlockCollision(new World(blocks)), start, 5, 0f, new MovementKeys());
        Assert.Equal(start, p);
    }

    [Theory]
    [InlineData(10, "base:stone", false)]
    [InlineData(11, "base:stone", false)]
    [InlineData(12, "base:stone", true)]
    [InlineData(10, "base:torch", true)]
    public void Cannot_place_a_block_inside_own_body(int y, string block, bool allowed)
    {
        var r = new Room();
        var body = PlayerMotion.Body(r.Position);
        Assert.Equal(allowed, SinglePlacement.CanPlace(r.World, new WorldPos(8, y, 8), body, r.Blocks.IdOf(block)));
    }

    [Fact]
    public void Sneak_walks_at_30_percent_speed()
    {
        // #534: しゃがみ（Shift）は Minecraft と同じく 0.3 倍で歩く
        var r = new Room();
        r.Run(0.5);
        r.Hold(MoveKey.Down);
        r.Hold(MoveKey.Forward);
        var z = r.Position.Z;
        r.Run(2);
        float moved = z - r.Position.Z;
        Assert.InRange(moved, PlayerMotion.WalkSpeed * 0.3 * 2 - 0.3, PlayerMotion.WalkSpeed * 0.3 * 2 + 0.05);
    }

    [Fact]
    public void Sneak_overrides_sprint()
    {
        var r = new Room();
        r.Run(0.5);
        r.Hold(MoveKey.Down);
        r.Hold(MoveKey.Sprint);
        r.Hold(MoveKey.Forward);
        var z = r.Position.Z;
        r.Run(2);
        Assert.InRange(z - r.Position.Z, PlayerMotion.WalkSpeed * 0.3 * 2 - 0.3, PlayerMotion.WalkSpeed * 0.3 * 2 + 0.05);
        Assert.False(r.Motion.Sprinting);
    }

    [Fact]
    public void Sneak_stops_at_the_edge_and_walking_falls_off()
    {
        // #534: しゃがみは縁で止まる。普通に歩くと落ちる（対照）。床は x が 9 以上だけ空気にする
        static Room Ledge()
        {
            var room = new Room();
            for (int x = 9; x < 32; x++)
            for (int z = -16; z < 32; z++)
                room.World.SetBlock(new WorldPos(x, 9, z), PlaceableSlots.AirId, Facing.North);
            return room;
        }

        var sneaking = Ledge();
        sneaking.Run(0.5);
        sneaking.Hold(MoveKey.Down);
        sneaking.Hold(MoveKey.Right);
        sneaking.Run(3);
        Assert.True(sneaking.Position.X < 9.35f, sneaking.Position.ToString());
        Assert.Equal(10f, sneaking.Feet, 3);

        var walking = Ledge();
        walking.Run(0.5);
        walking.Hold(MoveKey.Right);
        walking.Run(3);
        Assert.True(walking.Position.X > 12f, walking.Position.ToString());
    }

    [Fact]
    public void Sprinting_is_reported_while_running()
    {
        var r = new Room();
        r.Run(0.5);
        Assert.False(r.Motion.Sprinting);
        r.Hold(MoveKey.Forward);
        r.Hold(MoveKey.Sprint);
        r.Run(0.2);
        Assert.True(r.Motion.Sprinting);
        r.Keys.Set(MoveKey.Forward, false);
        r.Run(0.2);
        Assert.False(r.Motion.Sprinting);
    }

    // 落下ダメージ（#479）。床の上面は足元 10。飛行・梯子では数え直し、飛行を切った高さから数える。

    [Fact]
    public void Landing_after_a_fall_of_six_blocks_deals_three_damage_once()
    {
        var r = new Room { Position = new Vec3(8.5f, 16 + Eye, 8.5f) };
        r.Run(3);
        Assert.Equal(10f, r.Feet, 3);
        Assert.Equal(3, r.Motion.TakeFallDamage());
        Assert.Equal(0, r.Motion.TakeFallDamage());
    }

    [Fact]
    public void Fall_of_three_blocks_or_less_deals_no_damage()
    {
        var r = new Room { Position = new Vec3(8.5f, 13 + Eye, 8.5f) };
        r.Run(3);
        Assert.Equal(10f, r.Feet, 3);
        Assert.Equal(0, r.Motion.TakeFallDamage());
    }

    [Fact]
    public void Ladder_resets_the_fall_height()
    {
        var r = new Room { Position = new Vec3(8.5f, 20 + Eye, 8.5f) };
        r.Set(8, 16, 8, "base:ladder");
        r.Run(3);
        Assert.Equal(10f, r.Feet, 3);
        // 梯子のマス（高さ 16）に触れた後の落下は 6 ブロック（20 から数えると 7 になる）
        Assert.Equal(3, r.Motion.TakeFallDamage());
    }

    [Fact]
    public void Landing_from_flight_deals_no_damage()
    {
        var r = new Room { Position = new Vec3(8.5f, 20 + Eye, 8.5f) };
        r.Motion.Flying = true;
        r.Run(1);
        r.Keys.Set(MoveKey.Down, true);
        r.Run(5);
        Assert.False(r.Motion.Flying);
        Assert.Equal(10f, r.Feet, 3);
        Assert.Equal(0, r.Motion.TakeFallDamage());
    }

    [Fact]
    public void Cutting_flight_in_the_air_counts_the_fall_from_the_cut_height()
    {
        var r = new Room { Position = new Vec3(8.5f, 20 + Eye, 8.5f) };
        r.Motion.Flying = true;
        r.Keys.Set(MoveKey.Up, true);
        r.Run(1);
        r.Keys.Set(MoveKey.Up, false);
        r.Run(0.5); // 止まってから切る（位置が刻みの途中にならないように）
        float cut = r.Feet;
        Assert.True(cut > 25f, cut.ToString());
        r.Motion.Flying = false;
        r.Run(4);
        Assert.Equal(10f, r.Feet, 3);
        Assert.Equal(FallDamage.ForHeight(cut - 10), r.Motion.TakeFallDamage());
    }

    [Fact]
    public void Moving_the_body_from_outside_restarts_the_fall_height()
    {
        var r = new Room { Position = new Vec3(8.5f, 20 + Eye, 8.5f) };
        r.Run(0.3);
        r.Position = new Vec3(8.5f, 15.5f + Eye, 8.5f); // リスポーンや瞬間移動
        r.Run(3);
        Assert.Equal(10f, r.Feet, 3);
        Assert.Equal(FallDamage.ForHeight(5.5), r.Motion.TakeFallDamage());
    }

    [Fact]
    public void A_reloaded_motion_counts_the_fall_from_the_loaded_height()
    {
        var r = new Room { Position = new Vec3(8.5f, 20 + Eye, 8.5f) };
        r.Run(0.3);
        var eye = r.Position; // 落下の途中で保存して読み直す
        var reloaded = new PlayerMotion();
        for (int i = 0; i < 180; i++) eye = reloaded.Update(r.Collision, eye, 1.0 / 60, 0f, r.Keys);
        Assert.Equal(10f, eye.Y - Eye, 3);
        Assert.Equal(FallDamage.ForHeight(r.Position.Y - Eye - 10), reloaded.TakeFallDamage());
    }
}
