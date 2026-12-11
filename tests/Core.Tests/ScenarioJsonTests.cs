using SandBox.Core;

namespace Core.Tests;

public class ScenarioJsonTests
{
    [Fact]
    public void Parse_Minimal()
    {
        var s = ScenarioJson.Parse("{\"name\":\"n\",\"steps\":[{\"wait\":0.5},{\"snap\":\"a\",\"expect\":[{\"look_block\":null}]}]}", out var error);

        Assert.Equal("", error);
        Assert.NotNull(s);
        Assert.Equal("n", s!.Name);
        Assert.Equal(8, s.Setup.PlayerX);
        Assert.Equal(12, s.Setup.PlayerY);
        Assert.Equal(8, s.Setup.PlayerZ);
        Assert.Equal(0, s.Setup.YawDegrees);
        Assert.Equal(0, s.Setup.PitchDegrees);
        Assert.Empty(s.Setup.Blocks);
        Assert.Equal(2, s.Steps.Count);
        Assert.Equal(new WaitStep(0.5), s.Steps[0]);
    }

    [Fact]
    public void Parse_AllStepKinds()
    {
        const string json = @"{
          ""name"": ""all"",
          ""steps"": [
            { ""key"": ""E"", ""hold_seconds"": 1.5 },
            { ""key"": ""Space"" },
            { ""click"": ""right"" },
            { ""snap"": ""look-at-door"", ""within_seconds"": 2,
              ""expect"": [
                { ""selected_block"": ""base:stone"" },
                { ""look_block"": ""base:door"" },
                { ""block_at"": { ""pos"": [8, 9, 4], ""block"": ""base:door"" } },
                { ""state_at"": { ""pos"": [8, 9, 4], ""state"": ""open"" } }
              ] },
            { ""snap"": ""nothing"", ""expect"": [ { ""look_block"": null } ] }
          ]
        }";

        var s = ScenarioJson.Parse(json, out var error);

        Assert.Equal("", error);
        Assert.NotNull(s);
        Assert.Equal(5, s!.Steps.Count);
        Assert.Equal(new KeyStep("E", 1.5), s.Steps[0]);
        Assert.Equal(new KeyStep("Space", 0), s.Steps[1]);
        Assert.Equal(new ClickStep("right"), s.Steps[2]);

        var snap = Assert.IsType<SnapStep>(s.Steps[3]);
        Assert.Equal("look-at-door", snap.Name);
        Assert.Equal(2, snap.WithinSeconds);
        Assert.Equal(4, snap.Expect.Count);
        Assert.Equal(new SelectedBlockExpect("base:stone"), snap.Expect[0]);
        Assert.Equal(new LookBlockExpect("base:door"), snap.Expect[1]);
        Assert.Equal(new BlockAtExpect(new WorldPos(8, 9, 4), "base:door"), snap.Expect[2]);
        Assert.Equal(new StateAtExpect(new WorldPos(8, 9, 4), "open"), snap.Expect[3]);

        var nothing = Assert.IsType<SnapStep>(s.Steps[4]);
        Assert.Equal(0, nothing.WithinSeconds);
        Assert.Equal(new LookBlockExpect(null), Assert.Single(nothing.Expect));
    }

    [Fact]
    public void Parse_SetupBlocks()
    {
        const string json = @"{
          ""name"": ""blocks"",
          ""setup"": { ""blocks"": [ { ""block"": ""base:door"", ""pos"": [8, 9, 4], ""facing"": ""south"" } ] },
          ""steps"": [{ ""snap"": ""a"", ""expect"": [{ ""look_block"": null }] }]
        }";

        var s = ScenarioJson.Parse(json, out var error);

        Assert.Equal("", error);
        Assert.NotNull(s);
        var block = Assert.Single(s!.Setup.Blocks);
        Assert.Equal(new SetupBlock("base:door", new WorldPos(8, 9, 4), Facing.South), block);
    }

    [Theory]
    [InlineData("{\"steps\":[{\"wait\":1}]}", "name")]
    [InlineData("{\"name\":\"n\"}", "steps")]
    [InlineData("{\"name\":\"n\",\"steps\":[]}", "steps")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"clik\":\"left\"}]}", "steps[0]")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"click\":\"middle\"}]}", "steps[0].click")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"wait\":61}]}", "steps[0].wait")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"key\":\"a b\"}]}", "steps[0].key")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"key\":\"a\",\"extra\":1}]}", "steps[0]")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"snap\":\"s\",\"expect\":[{\"look_block\":null}]},{\"snap\":\"s\"}]}", "steps[1].snap")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"snap\":\"s\",\"expect\":[{\"selected_block\":\"base:a\",\"look_block\":null}]}]}", "steps[0].expect[0]")]
    [InlineData("{\"name\":\"n\",\"setup\":{\"pitch_degrees\":90},\"steps\":[{\"wait\":1}]}", "setup.pitch_degrees")]
    [InlineData("{\"name\":\"n\",\"setup\":{\"blocks\":[{\"block\":\"BAD\",\"pos\":[0,0,0]}]},\"steps\":[{\"wait\":1}]}", "setup.blocks[0].block")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"wait\":1", "")]
    public void Parse_Errors(string json, string expectedInError)
    {
        var s = ScenarioJson.Parse(json, out var error);

        Assert.Null(s);
        Assert.False(string.IsNullOrEmpty(error));
        Assert.Contains(expectedInError, error);
    }

    [Fact]
    public void Parse_NoSnapStep_Fails()
    {
        var s = ScenarioJson.Parse("{\"name\":\"n\",\"steps\":[{\"key\":\"1\"}]}", out var error);

        Assert.Null(s);
        Assert.Contains("steps", error);
        Assert.Contains("撮影するステップ（snap）が 1 つもありません", error);
    }

    [Fact]
    public void Parse_SnapWithoutExpect_Fails()
    {
        var s = ScenarioJson.Parse("{\"name\":\"n\",\"steps\":[{\"snap\":\"a\"}]}", out var error);

        Assert.Null(s);
        Assert.Contains("steps[0].expect", error);
        Assert.Contains("検査（expect）が 1 つもありません", error);
    }

    [Fact]
    public void Parse_SnapWithEmptyExpect_Fails()
    {
        var s = ScenarioJson.Parse("{\"name\":\"n\",\"steps\":[{\"snap\":\"a\",\"expect\":[]}]}", out var error);

        Assert.Null(s);
        Assert.Contains("steps[0].expect", error);
        Assert.Contains("検査（expect）が 1 つもありません", error);
    }

    [Fact]
    public void Parse_ValidScenarioWithSnapAndExpect_Succeeds()
    {
        var s = ScenarioJson.Parse(
            "{\"name\":\"n\",\"steps\":[{\"key\":\"1\"},{\"snap\":\"a\",\"expect\":[{\"selected_block\":\"base:stone\"}]}]}",
            out var error);

        Assert.Equal("", error);
        Assert.NotNull(s);
        Assert.Equal(2, s!.Steps.Count);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("")]
    public void Parse_NeverThrows(string json)
    {
        var s = ScenarioJson.Parse(json, out _);

        Assert.Null(s);
    }
}
