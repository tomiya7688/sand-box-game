using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #467 の残り: 落下を和らげるブロックと係数を mod JSON（fall_multiplier）で指定する。
// エンジンは液体・係数の値だけを見る（ブロック ID は見ない）。
public class FallSoftenTests
{
    private const string Base = "{\"id\":\"m:b\",\"color\":[1,2,3]";

    [Fact]
    public void Default_multiplier_is_one()
    {
        var def = BlockJson.Parse(Base + "}", out var error);
        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.Equal(1.0, def!.FallMultiplier);
    }

    [Fact]
    public void Multiplier_from_json_is_kept()
    {
        var def = BlockJson.Parse(Base + ",\"fall_multiplier\":0.2}", out var error);
        Assert.NotNull(def);
        Assert.Equal("", error);
        Assert.Equal(0.2, def!.FallMultiplier);
    }

    [Fact]
    public void Null_multiplier_means_default()
    {
        var def = BlockJson.Parse(Base + ",\"fall_multiplier\":null}", out var error);
        Assert.NotNull(def);
        Assert.Equal(1.0, def!.FallMultiplier);
    }

    [Theory]
    [InlineData("-0.1")]
    [InlineData("10.5")]
    [InlineData("\"0.5\"")]
    [InlineData("true")]
    public void Invalid_multiplier_drops_the_block_with_an_error(string value)
    {
        var def = BlockJson.Parse(Base + ",\"fall_multiplier\":" + value + "}", out var error);
        Assert.Null(def);
        Assert.Contains("fall_multiplier", error);
    }

    [Fact]
    public void Multiplier_scales_the_damage_and_rounds_down()
    {
        Assert.Equal(3, FallDamage.ForHeight(6.0));
        Assert.Equal(0, FallDamage.ForHeight(6.0, 0.2)); // 3 × 0.2 = 0.6 → 0
        Assert.Equal(3, FallDamage.ForHeight(10.0, 0.5)); // 7 × 0.5 = 3.5 → 3
        Assert.Equal(7, FallDamage.ForHeight(10.0, 1.0));
        Assert.Equal(0, FallDamage.ForHeight(10.0, 0.0));
        Assert.Equal(0, FallDamage.ForHeight(10.0, double.NaN));
        Assert.Equal(0, FallDamage.ForHeight(2.0, 5.0)); // 無傷の距離は係数でも変わらない
    }

    [Fact]
    public void Landing_on_a_softening_block_deals_scaled_damage()
    {
        var r = new SoftenRoom();
        r.Blocks.Register(new BlockDefinition("m:hay", false, new Color32(200, 180, 60), FallMultiplier: 0.2));
        r.Set(8, 9, 8, "m:hay");
        r.Position = new Vec3(8.5f, (float)(20 + PlayerMotion.EyeHeight), 8.5f);
        r.Run(3);
        // 落下距離は 10（床の上面 10 から 20）。通常は 7 だが、干し草の係数 0.2 で 1（7 × 0.2 = 1.4 → 1）
        Assert.Equal(1, r.Motion.TakeFallDamage());
    }

    [Fact]
    public void Landing_in_a_liquid_deals_no_damage()
    {
        var r = new SoftenRoom();
        r.Set(8, 10, 8, "base:water");
        r.Position = new Vec3(8.5f, (float)(20 + PlayerMotion.EyeHeight), 8.5f);
        r.Run(3);
        Assert.Equal(10f, r.Position.Y - PlayerMotion.EyeHeight, 3);
        Assert.Equal(0, r.Motion.TakeFallDamage());
    }

    [Fact]
    public void Landing_on_an_unlisted_block_keeps_full_damage()
    {
        var r = new SoftenRoom();
        r.Position = new Vec3(8.5f, (float)(20 + PlayerMotion.EyeHeight), 8.5f);
        r.Run(3);
        Assert.Equal(7, r.Motion.TakeFallDamage());
    }

    // 読み込み済みの mod（base）の上に、テスト用のブロックを登録する部屋。床は y = 9 の石（上面 10）
    private sealed class SoftenRoom
    {
        public readonly BlockRegistry Blocks = new();
        public readonly PlayerMotion Motion = new();
        public readonly MovementKeys Keys = new();
        public readonly World World;
        public readonly BlockCollision Collision;
        public Vec3 Position;

        public SoftenRoom()
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (!File.Exists(Path.Combine(root!.FullName, "project.godot"))) root = root.Parent;
            var report = new LoadReport();
            new ModLoader(Blocks, new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry()).LoadMods(Path.Combine(root.FullName, "mods"));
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

        public void Set(int x, int y, int z, string name) =>
            World.SetBlock(new WorldPos(x, y, z), Blocks.IdOf(name), Facing.North);

        public void Run(double seconds, double frame = 1.0 / 60)
        {
            for (double t = 0; t < seconds - 1e-9; t += frame)
                Position = Motion.Update(Collision, Position, Math.Min(frame, seconds - t), 0f, Keys);
        }
    }
}
