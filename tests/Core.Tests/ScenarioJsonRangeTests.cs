using SandBox.Core;

namespace Core.Tests;

/// <summary>台本の setup.blocks の範囲検査（高さ 0〜255、fill の数え上げの上限）を、読み込みの時点で行うことを確かめる。</summary>
public class ScenarioJsonRangeTests
{
    private static string WithBlock(string blockJson) =>
        "{\"name\":\"n\",\"setup\":{\"blocks\":[" + blockJson + "]},\"steps\":[{\"wait\":0.5},{\"snap\":\"a\",\"expect\":[{\"look_block\":null}]}]}";

    [Theory]
    [InlineData("{\"block\":\"base:stone\",\"pos\":[1,-1,1]}", "-1")]
    [InlineData("{\"block\":\"base:stone\",\"pos\":[1,256,1]}", "256")]
    public void PosYOutsideZeroToTwoFiftyFiveIsRejectedAtParse(string blockJson, string offendingY)
    {
        var scenario = ScenarioJson.Parse(WithBlock(blockJson), out var error);

        Assert.Null(scenario);
        Assert.Contains($"pos の y は 0〜255 の範囲で指定してください: {offendingY}", error);
    }

    [Theory]
    [InlineData("{\"block\":\"base:stone\",\"pos\":[1,0,1]}")]
    [InlineData("{\"block\":\"base:stone\",\"pos\":[1,255,1]}")]
    public void PosYAtZeroAndTwoFiftyFiveIsAcceptedAtParse(string blockJson)
    {
        var scenario = ScenarioJson.Parse(WithBlock(blockJson), out var error);

        Assert.NotNull(scenario);
        Assert.True(string.IsNullOrEmpty(error), $"エラーなしで読めるはず: {error}");
        Assert.Single(scenario!.Setup.Blocks);
    }

    [Fact]
    public void FillYRangeReachingTwoFiftySixIsRejectedAtParse()
    {
        var scenario = ScenarioJson.Parse(WithBlock("{\"block\":\"base:stone\",\"fill\":[0,255,0,0,256,0]}"), out var error);

        Assert.Null(scenario);
        Assert.Contains("fill の y1 と y2 は 0〜255 の範囲で指定してください: 255〜256", error);
    }

    [Fact]
    public void FillYRangeZeroToTwoFiftyFiveIsAcceptedAtParse()
    {
        // y 0〜255 は 256 マス。範囲の両端（0 と 255）を含むので通るべき。
        var scenario = ScenarioJson.Parse(WithBlock("{\"block\":\"base:stone\",\"fill\":[0,0,0,0,255,0]}"), out var error);

        Assert.NotNull(scenario);
        Assert.True(string.IsNullOrEmpty(error), $"エラーなしで読めるはず: {error}");
        Assert.Equal(256, scenario!.Setup.Blocks.Count);
    }

    [Fact]
    public void FillOfExactlyMaxCellsIsAcceptedAtParse()
    {
        // x 0〜15（16）× y 0〜255（256）× z 0（1）= 4096 マス。上限ちょうどは通るべき。
        var scenario = ScenarioJson.Parse(WithBlock("{\"block\":\"base:stone\",\"fill\":[0,0,0,15,255,0]}"), out var error);

        Assert.NotNull(scenario);
        Assert.True(string.IsNullOrEmpty(error), $"エラーなしで読めるはず: {error}");
        Assert.Equal(4096, scenario!.Setup.Blocks.Count);
    }

    [Fact]
    public void FillCellCountOverflowIsRejectedAtParseWithoutLooping()
    {
        // 各軸の幅は 2^32 で、3 つの積は long でも 0 に折り返す。上限の検査が通ってしまうと、数え上げが終わらない。
        var json = WithBlock("{\"block\":\"base:stone\",\"fill\":[-2147483648,-2147483648,0,2147483647,2147483647,0]}");
        var task = Task.Run(() =>
        {
            var scenario = ScenarioJson.Parse(json, out var error);
            return (scenario, error);
        });

        Assert.True(task.Wait(TimeSpan.FromSeconds(10)), "Parse が 10 秒以内に返らなかった（fill のマス数の数え上げが回り続けている）");
        var (parsed, parseError) = task.Result;
        Assert.Null(parsed);
        Assert.Contains("fill で置くマスの合計が 4096 を超えています", parseError);
    }

    [Fact]
    public void FillAtInt32MaxParsesWithOneCellWithoutLooping()
    {
        // 最大値 int.MaxValue の x は x++ で折り返し、終わらない。1 マスの fill は上限を超えないので通るべき。
        var json = WithBlock("{\"block\":\"base:stone\",\"fill\":[2147483647,0,0,2147483647,0,0]}");
        var task = Task.Run(() =>
        {
            var scenario = ScenarioJson.Parse(json, out var error);
            return (scenario, error);
        });

        Assert.True(task.Wait(TimeSpan.FromSeconds(10)), "Parse が 10 秒以内に返らなかった（fill の x の数え上げが int.MaxValue で折り返して回り続けている）");
        var (parsed, parseError) = task.Result;
        Assert.NotNull(parsed);
        Assert.True(string.IsNullOrEmpty(parseError), $"エラーなしで読めるはず: {parseError}");
        Assert.Single(parsed!.Setup.Blocks);
    }
}
