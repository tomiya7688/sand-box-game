using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 看板の文字と火の境界を確かめるテスト（失敗は発見として残す。src/ は直さない）。
// 看板: SignText.Validate の上限（コードポイント 60、最大 4 行、対になっていないサロゲート）。
// 火: docs/superpowers/specs/2027-01-03-fire-block-design.md の定義をそのまま使い、エンジンで動かす。
public class SignFireEdgeHuntTests
{
    // ---- 看板 ----

    [Fact]
    public void Sign_SixtyEmojiSurrogatePairs_IsAccepted()
    {
        // 絵文字 1 個は UTF-16 で 2 単位・コードポイント 1 個。60 個は 120 単位だが 60 文字として通る想定。
        var text = string.Concat(Enumerable.Repeat("\U0001F600", 60));
        Assert.Equal(120, text.Length);
        Assert.True(SignText.Validate(text).Ok);
    }

    [Fact]
    public void Sign_SixtyOneEmojiSurrogatePairs_IsRejected()
    {
        var text = string.Concat(Enumerable.Repeat("\U0001F600", 61));
        Assert.False(SignText.Validate(text).Ok);
    }

    [Fact]
    public void Sign_FourthLineBreak_IsAccepted()
    {
        // 4 行目の先頭で改行されている（改行は 3 個）。4 行ちょうどは通る想定。
        Assert.True(SignText.Validate("一\n二\n三\n四").Ok);
    }

    [Fact]
    public void Sign_TrailingBreakMakesFifthLine_IsRejected()
    {
        // 4 行の文字の後ろに改行を 1 つ足すと 5 行目になる。拒否される想定。
        Assert.False(SignText.Validate("一\n二\n三\n四\n").Ok);
    }

    [Fact]
    public void Sign_CombiningSequenceSixtyCodePoints_IsAccepted()
    {
        // "e" + 結合アクセント U+0301 の組を 30 個。コードポイント 60 個（見た目の文字は 30 個）。
        var text = string.Concat(Enumerable.Repeat("e\u0301", 30));
        Assert.Equal(60, CodePointCount(text));
        Assert.True(SignText.Validate(text).Ok);
    }

    [Fact]
    public void Sign_CombiningSequenceSixtyOneCodePoints_IsRejected()
    {
        // 組を 30 個 + 結合記号 1 個 = 61 コードポイント。見た目は 30 文字でも拒否される想定（コードポイント基準）。
        var text = string.Concat(Enumerable.Repeat("e\u0301", 30)) + "\u0301";
        Assert.Equal(61, CodePointCount(text));
        Assert.False(SignText.Validate(text).Ok);
    }

    [Fact]
    public void Sign_HighSurrogateBeforeLineBreak_IsRejected()
    {
        // 上位サロゲートの直後が改行。対になっていないので拒否される想定。
        Assert.False(SignText.Validate("\uD83D\n").Ok);
    }

    private static int CodePointCount(string s)
    {
        int n = 0;
        for (int i = 0; i < s.Length; i++)
        {
            if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1])) i++;
            n++;
        }
        return n;
    }

    // ---- 火（設計書の定義をそのまま使う） ----

    // docs/superpowers/specs/2027-01-03-fire-block-design.md の火の定義（base:water は水ブロック）
    private const string FireJson = """
    { "id": "base:fire", "initial": "burning", "states": {
      "burning": { "transitions": [{ "when": { "any": [
          { "timer": 100 },
          { "neighbor": { "dir": "up", "block": "base:water" } },
          { "neighbor": { "dir": "down", "block": "base:water" } },
          { "neighbor": { "dir": "north", "block": "base:water" } },
          { "neighbor": { "dir": "east", "block": "base:water" } },
          { "neighbor": { "dir": "south", "block": "base:water" } },
          { "neighbor": { "dir": "west", "block": "base:water" } }] }, "to": "out" }] },
      "out": { "on_enter": [{ "replace": { "block": "base:air" } }] } } }
    """;

    private static readonly Color32 Gray = new(128, 128, 128);

    private sealed class FireRig
    {
        public World World { get; }
        public Chunk Chunk { get; }
        public ActiveBehaviorSet Active { get; } = new();
        public BehaviorEngine Engine { get; }
        public ushort FireId { get; }
        public ushort WaterId { get; }
        public ushort AirId { get; }

        public FireRig(BehaviorDefinition fire)
        {
            var registry = new BlockRegistry();
            World = new World(registry);
            Chunk = new Chunk(new ChunkPos(0, 0));
            World.AddChunk(Chunk);
            FireId = registry.Register(new BlockDefinition("base:fire", false, Gray, "base:fire"));
            WaterId = registry.Register(new BlockDefinition("base:water", false, Gray, Liquid: true));
            AirId = registry.IdOf("base:air");
            Engine = new BehaviorEngine(World, new Dictionary<ushort, BehaviorDefinition> { [FireId] = fire }, Active, seed: 0);
        }

        public void PlaceFire(WorldPos pos)
        {
            World.SetBlock(pos, FireId);
            Active.Add(pos);
        }
    }

    [Fact]
    public void Fire_JsonFromDesign_Parses()
    {
        var def = BehaviorJson.Parse(FireJson, out var error);
        Assert.True(def is not null, error);
    }

    [Fact]
    public void Fire_WithNoFuel_StaysForNinetyNineTicks_ThenBecomesAir()
    {
        // 燃料（隣の板など）が無い火も、設計どおりタイマー 100 で消える想定。
        var fire = BehaviorJson.Parse(FireJson, out var error);
        Assert.True(fire is not null, error);
        var rig = new FireRig(fire!);
        var pos = new WorldPos(4, 10, 4);
        rig.PlaceFire(pos);

        for (int i = 0; i < 99; i++) rig.Engine.Tick();
        Assert.Equal(rig.FireId, rig.World.GetBlock(pos));

        rig.Engine.Tick();
        Assert.Equal(rig.AirId, rig.World.GetBlock(pos));
    }

    [Theory]
    [InlineData(0, 1, 0)]   // up
    [InlineData(0, -1, 0)]  // down
    [InlineData(0, 0, -1)]  // north
    [InlineData(1, 0, 0)]   // east
    [InlineData(0, 0, 1)]   // south
    [InlineData(-1, 0, 0)]  // west
    public void Fire_NextToWater_GoesOutOnFirstTick(int dx, int dy, int dz)
    {
        var fire = BehaviorJson.Parse(FireJson, out var error);
        Assert.True(fire is not null, error);
        var rig = new FireRig(fire!);
        var pos = new WorldPos(4, 10, 4);
        var water = new WorldPos(4 + dx, 10 + dy, 4 + dz);
        rig.PlaceFire(pos);
        rig.World.SetBlock(water, rig.WaterId);

        rig.Engine.Tick();
        Assert.Equal(rig.AirId, rig.World.GetBlock(pos));
    }
}
