using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 就寝で夜を飛ばす（#314）。ブロック ID はこのテスト専用の架空のもの。
// 時刻の作用 set_time は、ブロックの右クリックで実行され、DayCycle の時刻を書き換える。
public class SleepSkipsNightTests
{
    private static readonly WorldPos P = new(4, 10, 4);
    private const string Click = "{\"player_interact\":true}";

    // idle -(when)-> done(on_enter) -(timer 1)-> idle
    private static string Machine(string when, params string[] onEnter) =>
        "{\"id\":\"zz:m\",\"initial\":\"idle\",\"states\":{"
        + "\"idle\":{\"transitions\":[{\"when\":" + when + ",\"to\":\"done\"}]},"
        + "\"done\":{\"on_enter\":[" + string.Join(",", onEnter) + "],"
        + "\"transitions\":[{\"when\":{\"timer\":1},\"to\":\"idle\"}]}}}";

    [Fact]
    public void SleepSkipsNightWhenAllPlayersAsleep()
    {
        // 夜（12000〜23999）の時刻から、就寝の作用（時刻 0 = 夜明け）を実行する
        var day = new DayCycle(13000);
        Assert.True(DayCycle.IsNight(day.TimeOfDay), "前提: 開始時刻は夜であること");

        var registry = new BlockRegistry();
        var world = new World(registry);
        world.AddChunk(new Chunk(new ChunkPos(0, 0)));
        var machine = registry.Register(new BlockDefinition("zz:machine", true, new Color32(1, 2, 3), "zz:m"));
        var json = Machine(Click, "{\"set_time\":{\"time\":0}}");
        var def = BehaviorJson.Parse(json, out var error);
        Assert.True(def is not null, error);

        var active = new ActiveBehaviorSet();
        var engine = new BehaviorEngine(world, new Dictionary<ushort, BehaviorDefinition> { [machine] = def! }, active, seed: 0,
            setTimeOfDay: t => day.SetTime(t));
        world.SetBlock(P, machine);
        active.Add(P);

        var player = new PlayerState(new WorldPos(0, 0, 0));
        engine.Interact(P, player);
        engine.Tick();

        Assert.Equal(0, day.TimeOfDay);
        Assert.False(DayCycle.IsNight(day.TimeOfDay), "就寝の後は夜明け（昼）であること");
    }
}
