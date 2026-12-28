using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 遷移の効果で、知らない動詞と push の limit が 0 以下のものを読み込み時に拒否することを固定する。
public class BehaviorEffectVerbLimitTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "effverb_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    private (LoadReport report, BehaviorRegistry behaviors) LoadState(string onEnterValue)
    {
        var dir = Path.Combine(_tmp, "m", "behaviors");
        Directory.CreateDirectory(dir);
        var json = "{\"id\":\"m:x\",\"initial\":\"s\",\"states\":{\"s\":{\"on_enter\":" + onEnterValue + "}}}";
        File.WriteAllText(Path.Combine(dir, "x.json"), json);
        var blocks = Path.Combine(_tmp, "base", "blocks");
        Directory.CreateDirectory(blocks);
        File.WriteAllText(Path.Combine(blocks, "head.json"), "{ \"id\": \"base:piston_head\", \"color\": [1,2,3] }");
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        new ModLoader(new BlockRegistry(), new ItemRegistry(), report, behaviors).LoadMods(_tmp);
        return (report, behaviors);
    }

    [Theory]
    [InlineData("[{\"psuh\":{\"dir\":\"front\",\"limit\":1,\"ticks\":1}}]", "states.s.on_enter[0]: 未知のキーです: psuh")]
    [InlineData("[{\"explode\":{\"power\":3}}]", "states.s.on_enter[0]: 未知のキーです: explode")]
    public void UnknownVerb_IsRejectedAtLoad_NamingVerbAndPath(string onEnter, string expected)
    {
        var (report, behaviors) = LoadState(onEnter);
        var warning = Assert.Single(report.Warnings);
        Assert.Contains(expected, warning);
        Assert.False(behaviors.TryGet("m:x", out _));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-12)]
    public void PushLimit_ZeroOrNegative_IsRejectedAtLoad_WithPath(int limit)
    {
        var (report, behaviors) = LoadState("[{\"push\":{\"dir\":\"front\",\"limit\":" + limit + ",\"ticks\":1}}]");
        var warning = Assert.Single(report.Warnings);
        Assert.Contains("states.s.on_enter[0].push.limit: 1〜12 の整数である必要があります", warning);
        Assert.False(behaviors.TryGet("m:x", out _));
    }
}
