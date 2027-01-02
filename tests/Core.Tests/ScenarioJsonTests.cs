using Range = SandBox.Core.Range;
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

    [Fact]
    public void Parse_SetupBlockFill_ExpandsToEveryCell()
    {
        const string json = @"{
          ""name"": ""fill"",
          ""setup"": { ""blocks"": [ { ""block"": ""base:grass"", ""fill"": [0, 9, 0, 1, 9, 1] } ] },
          ""steps"": [{ ""snap"": ""a"", ""expect"": [{ ""look_block"": null }] }]
        }";

        var s = ScenarioJson.Parse(json, out var error);

        Assert.Equal("", error);
        Assert.NotNull(s);
        Assert.Equal(4, s!.Setup.Blocks.Count);
        Assert.All(s.Setup.Blocks, b => Assert.Equal(new SetupBlock("base:grass", b.Pos, Facing.North), b));
        Assert.Equal(new[] { new WorldPos(0, 9, 0), new WorldPos(0, 9, 1), new WorldPos(1, 9, 0), new WorldPos(1, 9, 1) },
            s.Setup.Blocks.Select(b => b.Pos).ToArray());
    }

    [Fact]
    public void Parse_SetupBlockFill_AndPosFormsCoexist()
    {
        const string json = @"{
          ""name"": ""mix"",
          ""setup"": { ""blocks"": [
            { ""block"": ""base:door"", ""pos"": [8, 9, 4], ""facing"": ""south"" },
            { ""block"": ""base:grass"", ""fill"": [0, 9, 0, 0, 9, 0] } ] },
          ""steps"": [{ ""snap"": ""a"", ""expect"": [{ ""look_block"": null }] }]
        }";

        var s = ScenarioJson.Parse(json, out var error);

        Assert.Equal("", error);
        Assert.NotNull(s);
        Assert.Equal(new SetupBlock("base:door", new WorldPos(8, 9, 4), Facing.South), s!.Setup.Blocks[0]);
        Assert.Equal(new SetupBlock("base:grass", new WorldPos(0, 9, 0), Facing.North), s.Setup.Blocks[1]);
    }

    [Fact]
    public void Parse_SetupBlockFill_AtTheCellLimit_IsAccepted()
    {
        const string json = @"{
          ""name"": ""limit"",
          ""setup"": { ""blocks"": [ { ""block"": ""base:grass"", ""fill"": [0, 0, 0, 15, 15, 15] } ] },
          ""steps"": [{ ""snap"": ""a"", ""expect"": [{ ""look_block"": null }] }]
        }";

        var s = ScenarioJson.Parse(json, out var error);

        Assert.Equal("", error);
        Assert.NotNull(s);
        Assert.Equal(4096, s!.Setup.Blocks.Count);
    }

    [Theory]
    [InlineData("{\"block\":\"base:grass\",\"fill\":[0,0,0,1,1]}", "setup.blocks[0].fill")]
    [InlineData("{\"block\":\"base:grass\",\"fill\":[0,0,0,1,1,\"1\"]}", "setup.blocks[0].fill")]
    [InlineData("{\"block\":\"base:grass\",\"fill\":[2,0,0,1,0,0]}", "setup.blocks[0].fill")]
    [InlineData("{\"block\":\"base:grass\",\"fill\":[0,3,0,0,1,0]}", "setup.blocks[0].fill")]
    [InlineData("{\"block\":\"base:grass\",\"fill\":[0,0,0,64,64,64]}", "setup.blocks[0].fill")]
    [InlineData("{\"block\":\"base:grass\",\"pos\":[0,0,0],\"fill\":[0,0,0,1,0,0]}", "setup.blocks[0]")]
    [InlineData("{\"block\":\"base:grass\"}", "setup.blocks[0]")]
    public void Parse_SetupBlockFillErrors(string blockJson, string expectedInError)
    {
        var json = "{\"name\":\"n\",\"setup\":{\"blocks\":[" + blockJson + "]},\"steps\":[{\"snap\":\"s\",\"expect\":[{\"look_block\":null}]}]}";

        var s = ScenarioJson.Parse(json, out var error);

        Assert.Null(s);
        Assert.Contains(expectedInError, error);
    }

    [Fact]
    public void Parse_EditorSteps_AndExpectFiles()
    {
        const string json = @"{ ""name"": ""ed"", ""expect_files"": [""mods/base/textures/a.png""],
          ""steps"": [
            { ""move"": [10, 20] },
            { ""drag"": { ""from"": [1, 2], ""via"": [[3, 4], [5, 6]], ""to"": [7, 8] } },
            { ""drag"": { ""from"": [1, 2], ""to"": [7, 8] } },
            { ""type"": ""arttest"" },
            { ""key"": ""ctrl+s"" },
            { ""snap"": ""s"", ""expect"": [ { ""look_block"": null } ] } ] }";

        var s = ScenarioJson.Parse(json, out var error);

        Assert.Equal("", error);
        Assert.NotNull(s);
        Assert.Equal(new MoveStep(10, 20), s!.Steps[0]);
        var drag = Assert.IsType<DragStep>(s.Steps[1]);
        Assert.Equal((1, 2), drag.From);
        Assert.Equal(new[] { (3, 4), (5, 6) }, drag.Via);
        Assert.Equal((7, 8), drag.To);
        Assert.Empty(Assert.IsType<DragStep>(s.Steps[2]).Via);
        Assert.Equal(new TypeStep("arttest"), s.Steps[3]);
        Assert.Equal(new KeyStep("ctrl+s", 0), s.Steps[4]);
        Assert.Equal(new[] { "mods/base/textures/a.png" }, s.ExpectFiles);
    }

    [Fact]
    public void Parse_CloseStep_StayOrExit_AndRejectsOthers()
    {
        const string ok = @"{ ""name"": ""c"", ""steps"": [ { ""close"": ""stay"" }, { ""close"": ""exit"" }, { ""snap"": ""s"", ""within_seconds"": 1, ""expect"": [ { ""look_block"": null } ] } ] }";
        var s = ScenarioJson.Parse(ok, out var error);
        Assert.True(string.IsNullOrEmpty(error), error);
        Assert.Equal(new CloseStep("stay"), s!.Steps[0]);
        Assert.Equal(new CloseStep("exit"), s.Steps[1]);

        const string bad = @"{ ""name"": ""c"", ""steps"": [ { ""close"": ""quit"" }, { ""snap"": ""s"", ""within_seconds"": 1, ""expect"": [ { ""look_block"": null } ] } ] }";
        ScenarioJson.Parse(bad, out var badError);
        Assert.False(string.IsNullOrEmpty(badError));
    }

    [Fact]
    public void Parse_ViewStep_PlayerOptional()
    {
        const string json = @"{ ""name"": ""v"", ""steps"": [
          { ""view"": { ""yaw_degrees"": 90, ""pitch_degrees"": -30 } },
          { ""view"": { ""player"": [1.5, 2, 3], ""yaw_degrees"": 0, ""pitch_degrees"": 10 } },
          { ""snap"": ""s"", ""within_seconds"": 1, ""expect"": [ { ""look_block"": null } ] } ] }";

        var s = ScenarioJson.Parse(json, out var error);

        Assert.True(string.IsNullOrEmpty(error), error);
        Assert.Equal(new ViewStep(null, 90, -30), s!.Steps[0]);
        Assert.Equal(new ViewStep(new WorldPoint(1.5, 2, 3), 0, 10), s.Steps[1]);
    }

    [Fact]
    public void Parse_ExpectPngSize()
    {
        const string json = @"{ ""name"": ""p"", ""expect_files"": [""mods/base/textures/a.png""],
          ""expect_png_size"": [ { ""file"": ""mods/base/textures/a.png"", ""width"": 64, ""height"": 64 } ],
          ""steps"": [ { ""snap"": ""s"", ""within_seconds"": 1, ""expect"": [ { ""look_block"": null } ] } ] }";

        var s = ScenarioJson.Parse(json, out var error);

        Assert.True(string.IsNullOrEmpty(error), error);
        Assert.NotNull(s);
        Assert.Equal(new PngSizeExpect("mods/base/textures/a.png", 64, 64), Assert.Single(s!.ExpectPngSizes!));
    }

    [Theory]
    [InlineData("{\"name\":\"n\",\"expect_png_size\":[{\"file\":\"a.png\",\"width\":0,\"height\":8}],\"steps\":[{\"snap\":\"s\",\"expect\":[{\"look_block\":null}]}]}", "expect_png_size[0]")]
    [InlineData("{\"name\":\"n\",\"expect_png_size\":[{\"file\":\"a.png\",\"width\":8}],\"steps\":[{\"snap\":\"s\",\"expect\":[{\"look_block\":null}]}]}", "expect_png_size[0]")]
    [InlineData("{\"name\":\"n\",\"expect_png_size\":[{\"file\":\"/etc/a.png\",\"width\":8,\"height\":8}],\"steps\":[{\"snap\":\"s\",\"expect\":[{\"look_block\":null}]}]}", "expect_png_size[0]")]
    [InlineData("{\"name\":\"n\",\"expect_png_size\":[{\"file\":\"a.png\",\"width\":8,\"height\":8,\"x\":1}],\"steps\":[{\"snap\":\"s\",\"expect\":[{\"look_block\":null}]}]}", "expect_png_size[0]")]
    [InlineData("{\"name\":\"n\",\"expect_png_size\":{},\"steps\":[{\"snap\":\"s\",\"expect\":[{\"look_block\":null}]}]}", "expect_png_size")]
    public void Parse_ExpectPngSizeErrors(string json, string expectedInError)
    {
        var s = ScenarioJson.Parse(json, out var error);

        Assert.Null(s);
        Assert.Contains(expectedInError, error);
    }

    [Theory]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"move\":[1]}]}", "steps[0].move")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"move\":[-1,2]}]}", "steps[0].move")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"drag\":{\"from\":[1,2]}}]}", "steps[0].drag.to")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"drag\":{\"from\":[1,2],\"to\":[3,4],\"x\":1}}]}", "steps[0].drag")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"type\":\"\"}]}", "steps[0].type")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"key\":\"ctrl+\"}]}", "steps[0].key")]
    [InlineData("{\"name\":\"n\",\"expect_files\":[\"../x\"],\"steps\":[{\"snap\":\"s\",\"expect\":[{\"look_block\":null}]}]}", "expect_files[0]")]
    [InlineData("{\"name\":\"n\",\"expect_files\":[\"/etc/x\"],\"steps\":[{\"snap\":\"s\",\"expect\":[{\"look_block\":null}]}]}", "expect_files[0]")]
    [InlineData("{\"name\":\"n\",\"expect_files\":[\"C:/x.png\"],\"steps\":[{\"snap\":\"s\",\"expect\":[{\"look_block\":null}]}]}", "expect_files[0]")]
    [InlineData("{\"name\":\"n\",\"expect_files\":[\"C:x.png\"],\"steps\":[{\"snap\":\"s\",\"expect\":[{\"look_block\":null}]}]}", "expect_files[0]")]
    [InlineData("{\"name\":\"n\",\"expect_png_size\":[{\"file\":\"C:/a.png\",\"width\":8,\"height\":8}],\"steps\":[{\"snap\":\"s\",\"expect\":[{\"look_block\":null}]}]}", "expect_png_size[0]")]
    [InlineData("{\"name\":\"n\",\"expect_files\":\"x\",\"steps\":[{\"snap\":\"s\",\"expect\":[{\"look_block\":null}]}]}", "expect_files")]
    public void Parse_EditorStepErrors(string json, string expectedInError)
    {
        var s = ScenarioJson.Parse(json, out var error);

        Assert.Null(s);
        Assert.Contains(expectedInError, error);
    }

    [Theory]
    [InlineData("{\"steps\":[{\"wait\":1}]}", "name")]
    [InlineData("{\"name\":\"n\"}", "steps")]
    [InlineData("{\"name\":\"n\",\"steps\":[]}", "steps")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"clik\":\"left\"}]}", "steps[0]")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"click\":\"wheel\"}]}", "steps[0].click")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"wait\":61}]}", "steps[0].wait")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"key\":\"a b\"}]}", "steps[0].key")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"key\":\"a\",\"extra\":1}]}", "steps[0]")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"snap\":\"s\",\"expect\":[{\"look_block\":null}]},{\"snap\":\"s\"}]}", "steps[1].snap")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"snap\":\"s\",\"expect\":[{\"selected_block\":\"base:a\",\"look_block\":null}]}]}", "steps[0].expect[0]")]
    [InlineData("{\"name\":\"n\",\"setup\":{\"pitch_degrees\":90},\"steps\":[{\"wait\":1}]}", "setup.pitch_degrees")]
    [InlineData("{\"name\":\"n\",\"setup\":{\"blocks\":[{\"block\":\"BAD\",\"pos\":[0,0,0]}]},\"steps\":[{\"wait\":1}]}", "setup.blocks[0].block")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"view\":{\"yaw_degrees\":0}},{\"snap\":\"s\",\"expect\":[{\"look_block\":null}]}]}", "steps[0].view")]
    [InlineData("{\"name\":\"n\",\"steps\":[{\"view\":{\"pitch_degrees\":0,\"yaw_degrees\":0,\"fov\":1}},{\"snap\":\"s\",\"expect\":[{\"look_block\":null}]}]}", "steps[0].view")]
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

    private static string SnapWith(string expectJson) =>
        "{\"name\":\"n\",\"steps\":[{\"snap\":\"a\",\"expect\":[" + expectJson + "]}]}";

    [Fact]
    public void Parse_BandLuminanceDelta()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"band_luminance_delta\":{\"a\":[0.1,0.3],\"b\":[0.6,0.9],\"min_delta\":12.5}}"), out var error);
        Assert.Equal("", error);
        var snap = Assert.IsType<SnapStep>(s!.Steps[0]);
        Assert.Equal(new BandLuminanceDeltaExpect(new Band(0.1, 0.3), new Band(0.6, 0.9), 12.5), snap.Expect[0]);
    }

    [Fact]
    public void Parse_BandBlueRedDelta()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"band_blue_red_delta\":{\"a\":[0,0.5],\"b\":[0.5,1],\"min_delta\":-3}}"), out var error);
        Assert.Equal("", error);
        var snap = Assert.IsType<SnapStep>(s!.Steps[0]);
        Assert.Equal(new BandBlueRedDeltaExpect(new Band(0, 0.5), new Band(0.5, 1), -3), snap.Expect[0]);
    }

    [Fact]
    public void Parse_ImageMeanColor_WithDefaults()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"image_mean_color\":{\"r\":[100,200],\"saturation\":[0,0.4]}}"), out var error);
        Assert.Equal("", error);
        var snap = Assert.IsType<SnapStep>(s!.Steps[0]);
        Assert.Equal(new ImageMeanColorExpect(new Range(100, 200), new Range(0, 255), new Range(0, 255), new Range(0, 0.4)), snap.Expect[0]);
    }

    [Fact]
    public void Parse_PointLuminanceRatio()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"point_luminance_ratio\":{\"a\":[1,2,3],\"b\":[4,5,6],\"min\":1.2}}"), out var error);
        Assert.Equal("", error);
        var snap = Assert.IsType<SnapStep>(s!.Steps[0]);
        Assert.Equal(new PointLuminanceRatioExpect(new WorldPoint(1, 2, 3), new WorldPoint(4, 5, 6), 1.2, null), snap.Expect[0]);
    }

    [Fact]
    public void Parse_PointFogDistance()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"point_fog_distance\":{\"near\":[1,2,3],\"far\":[4,5,6],\"min_gain\":20}}"), out var error);
        Assert.Equal("", error);
        var snap = Assert.IsType<SnapStep>(s!.Steps[0]);
        Assert.Equal(new PointFogDistanceExpect(new WorldPoint(1, 2, 3), new WorldPoint(4, 5, 6), 20), snap.Expect[0]);
    }

    [Fact]
    public void Parse_ImageExpectation_UnknownKey_Fails()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"band_luminance_delta\":{\"a\":[0,0.5],\"b\":[0.5,1],\"min_delta\":1,\"oops\":1}}"), out var error);
        Assert.Null(s);
        Assert.Contains("未知のキー", error);
        Assert.Contains("oops", error);
    }

    [Fact]
    public void Parse_BandLuminanceDelta_MissingMinDelta_Fails()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"band_luminance_delta\":{\"a\":[0,0.5],\"b\":[0.5,1]}}"), out var error);
        Assert.Null(s);
        Assert.Contains("min_delta", error);
    }

    [Fact]
    public void Parse_Band_OutOfRange_Fails()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"band_luminance_delta\":{\"a\":[0,1.5],\"b\":[0.5,1],\"min_delta\":1}}"), out var error);
        Assert.Null(s);
        Assert.Contains("expect[0]", error);
        Assert.Contains("band_luminance_delta", error);
        Assert.Contains("a", error);
        Assert.Contains("0〜1 の範囲", error);
    }

    [Fact]
    public void Parse_PointLuminanceRatio_MinAndMaxMissing_Fails()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"point_luminance_ratio\":{\"a\":[1,2,3],\"b\":[4,5,6]}}"), out var error);
        Assert.Null(s);
        Assert.Contains("point_luminance_ratio", error);
        Assert.Contains("min と max の少なくとも一方が必要です", error);
    }

    [Fact]
    public void Parse_ImageMeanColor_ReversedRange_Fails()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"image_mean_color\":{\"r\":[200,100]}}"), out var error);
        Assert.Null(s);
        Assert.Contains("image_mean_color", error);
        Assert.Contains("min <= max", error);
    }

    [Fact]
    public void Parse_Band_TopNotLessThanBottom_Fails()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"band_blue_red_delta\":{\"a\":[0.5,0.5],\"b\":[0.5,1],\"min_delta\":1}}"), out var error);
        Assert.Null(s);
        Assert.Contains("top", error);
    }

    [Fact]
    public void Parse_VisualScenarioFiles()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, "tests", "visual", "scenarios"))) dir = Path.GetDirectoryName(dir);
        Assert.NotNull(dir);
        foreach (var file in new[] { "visual-sky-fog.json", "visual-light.json", "visual-ao-corner.json", "visual-texture.json" })
        {
            var json = File.ReadAllText(Path.Combine(dir!, "tests", "visual", "scenarios", file));
            var s = ScenarioJson.Parse(json, out var error);
            Assert.Equal("", error);
            Assert.NotNull(s);
        }

        var sky = ScenarioJson.Parse(File.ReadAllText(Path.Combine(dir!, "tests", "visual", "scenarios", "visual-sky-fog.json")), out var e1)!;
        Assert.Equal("", e1);
        var skySnap = Assert.Single(sky.Steps.OfType<SnapStep>());
        Assert.Equal("01-sky-fog", skySnap.Name);
        Assert.Equal(5, skySnap.WithinSeconds);
        Assert.Equal(5, skySnap.Expect.Count);
        var blockAt = Assert.IsType<BlockAtExpect>(skySnap.Expect[0]);
        Assert.Equal("base:stone", blockAt.Block);
        Assert.Equal(new WorldPos(12, 9, 12), blockAt.Pos);
        var lum = Assert.IsType<BandLuminanceDeltaExpect>(skySnap.Expect[1]);
        Assert.Equal(new Band(0.38, 0.46), lum.A);
        Assert.Equal(new Band(0.0, 0.08), lum.B);
        Assert.Equal(10.17, lum.MinDelta);
        var br = Assert.IsType<BandBlueRedDeltaExpect>(skySnap.Expect[2]);
        Assert.Equal(new Band(0.0, 0.08), br.A);
        Assert.Equal(new Band(0.38, 0.46), br.B);
        Assert.Equal(25.30, br.MinDelta);
        var mean = Assert.IsType<ImageMeanColorExpect>(skySnap.Expect[3]);
        Assert.Equal(new SandBox.Core.Range(100, 185), mean.R);
        Assert.Equal(new SandBox.Core.Range(130, 240), mean.G);
        Assert.Equal(new SandBox.Core.Range(105, 200), mean.B);
        Assert.Equal(new SandBox.Core.Range(0.09, 0.4), mean.Saturation);
        var fog = Assert.IsType<PointFogDistanceExpect>(skySnap.Expect[4]);
        Assert.Equal(new WorldPoint(8.5, 9, 2.5), fog.Near);
        Assert.Equal(new WorldPoint(8.5, 9, -100), fog.Far);
        Assert.Equal(74.16, fog.MinGain);

        var light = ScenarioJson.Parse(File.ReadAllText(Path.Combine(dir!, "tests", "visual", "scenarios", "visual-light.json")), out var e2)!;
        Assert.Equal("", e2);
        var lightSnap = Assert.Single(light.Steps.OfType<SnapStep>());
        Assert.Equal("01-light", lightSnap.Name);
        Assert.Equal(2, lightSnap.Expect.Count);
        var lb = Assert.IsType<BlockAtExpect>(lightSnap.Expect[0]);
        Assert.Equal(new WorldPos(10, 9, 4), lb.Pos);
        var ratio = Assert.IsType<PointLuminanceRatioExpect>(lightSnap.Expect[1]);
        Assert.Equal(new WorldPoint(10.5, 10.0, 4.5), ratio.A);
        Assert.Equal(new WorldPoint(10.0, 9.5, 4.5), ratio.B);
        Assert.Equal(1.43, ratio.Min);
        Assert.Null(ratio.Max);

        var ao = ScenarioJson.Parse(File.ReadAllText(Path.Combine(dir!, "tests", "visual", "scenarios", "visual-ao-corner.json")), out var e3)!;
        Assert.Equal("", e3);
        Assert.Equal("visual-ao-corner", ao.Name);
        var aoSnap = Assert.Single(ao.Steps.OfType<SnapStep>());
        Assert.Equal("01-ao-corner", aoSnap.Name);
        Assert.Equal(5, aoSnap.WithinSeconds);
        var aoBlock = Assert.IsType<BlockAtExpect>(aoSnap.Expect[0]);
        Assert.Equal(new WorldPos(13, 9, 4), aoBlock.Pos);
        Assert.Equal("base:stone", aoBlock.Block);
        var aoRatio = Assert.IsType<PointLuminanceRatioExpect>(aoSnap.Expect[1]);
        Assert.Equal(new WorldPoint(12.85, 9.0, 5.15), aoRatio.A);
        Assert.Equal(new WorldPoint(9.5, 9.0, 7.5), aoRatio.B);
        Assert.Equal(0.82, aoRatio.Max);
        Assert.Null(aoRatio.Min);
    }

    [Fact]
    public void Parse_AoCornerScenario_SetupMatchesBrief()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, "tests", "visual", "scenarios"))) dir = Path.GetDirectoryName(dir);
        Assert.NotNull(dir);
        var ao = ScenarioJson.Parse(File.ReadAllText(Path.Combine(dir!, "tests", "visual", "scenarios", "visual-ao-corner.json")), out var error)!;
        Assert.Equal("", error);
        Assert.Equal(10.5, ao.Setup.PlayerX);
        Assert.Equal(13, ao.Setup.PlayerY);
        Assert.Equal(9.5, ao.Setup.PlayerZ);
        Assert.Equal(0, ao.Setup.YawDegrees);
        Assert.Equal(-45, ao.Setup.PitchDegrees);
        // 壁は石 10 個（y=9）。測る 2 点の床は、模様の絵を持たない丸石にする（草の絵の斑で比が揺れないように）
        Assert.Equal(12, ao.Setup.Blocks.Count);
        var walls = ao.Setup.Blocks.Where(b => b.Pos.Y == 9).ToList();
        Assert.Equal(10, walls.Count);
        Assert.All(walls, b => Assert.Equal("base:stone", b.Block));
        Assert.All(ao.Setup.Blocks.Except(walls), b => Assert.Equal(("base:cobblestone", 8), (b.Block, b.Pos.Y)));
    }

    // ---- region_variation ----

    [Fact]
    public void Parse_RegionVariation_HalfOmitted_DefaultsToFour()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"region_variation\":{\"at\":[1,2,3],\"min_stddev\":1.5}}"), out var error);
        Assert.Equal("", error);
        var snap = Assert.IsType<SnapStep>(s!.Steps[0]);
        Assert.Equal(new RegionVariationExpect(new WorldPoint(1, 2, 3), 4, 1.5), snap.Expect[0]);
    }

    [Fact]
    public void Parse_RegionVariation_HalfGiven()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"region_variation\":{\"at\":[1,2,3],\"half\":7,\"min_stddev\":2}}"), out var error);
        Assert.Equal("", error);
        var snap = Assert.IsType<SnapStep>(s!.Steps[0]);
        Assert.Equal(new RegionVariationExpect(new WorldPoint(1, 2, 3), 7, 2), snap.Expect[0]);
    }

    [Fact]
    public void Parse_RegionVariation_AtMissing_Fails()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"region_variation\":{\"min_stddev\":1}}"), out var error);
        Assert.Null(s);
        Assert.Contains("region_variation", error);
        Assert.Contains("at", error);
    }

    [Fact]
    public void Parse_RegionVariation_MinStdDevMissing_Fails()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"region_variation\":{\"at\":[1,2,3]}}"), out var error);
        Assert.Null(s);
        Assert.Contains("region_variation", error);
        Assert.Contains("min_stddev", error);
    }

    [Theory]
    [InlineData("0.5")]
    [InlineData("-1")]
    [InlineData("33")]
    public void Parse_RegionVariation_BadHalf_Fails(string half)
    {
        var s = ScenarioJson.Parse(SnapWith("{\"region_variation\":{\"at\":[1,2,3],\"half\":" + half + ",\"min_stddev\":1}}"), out var error);
        Assert.Null(s);
        Assert.Contains("half", error);
    }

    [Fact]
    public void Parse_RegionVariation_UnknownKey_Fails()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"region_variation\":{\"at\":[1,2,3],\"min_stddev\":1,\"bogus\":1}}"), out var error);
        Assert.Null(s);
        Assert.Contains("未知のキー", error);
        Assert.Contains("bogus", error);
    }

    [Fact]
    public void Parse_TextureScenario_MatchesBrief()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, "tests", "visual", "scenarios"))) dir = Path.GetDirectoryName(dir);
        Assert.NotNull(dir);
        var t = ScenarioJson.Parse(File.ReadAllText(Path.Combine(dir!, "tests", "visual", "scenarios", "visual-texture.json")), out var error)!;
        Assert.Equal("", error);
        Assert.Equal("visual-texture", t.Name);
        var snap = Assert.Single(t.Steps.OfType<SnapStep>());
        Assert.Equal("01-texture", snap.Name);
        Assert.Equal(5, snap.WithinSeconds);
        Assert.Equal(3, snap.Expect.Count);
        var blockAt = Assert.IsType<BlockAtExpect>(snap.Expect[0]);
        Assert.Equal(new WorldPos(10, 9, 4), blockAt.Pos);
        // 縁の枠がある既定の模様を測るので、絵を持たない丸石を使う（石は絵 art:stone になった）
        Assert.Equal("base:cobblestone", blockAt.Block);
        var rv = Assert.IsType<RegionVariationExpect>(snap.Expect[1]);
        Assert.Equal(new WorldPoint(10.5, 10.0, 4.5), rv.At);
        Assert.Equal(4, rv.Half);
        Assert.Equal(1.62, rv.MinStdDev);
        var ratio = Assert.IsType<PointLuminanceRatioExpect>(snap.Expect[2]);
        Assert.Equal(new WorldPoint(11.0, 10.0, 4.5), ratio.A);
        Assert.Equal(new WorldPoint(10.5, 10.0, 4.5), ratio.B);
        Assert.Equal(0.97, ratio.Max);
        Assert.Null(ratio.Min);
        Assert.Equal(10.5, t.Setup.PlayerX);
        Assert.Equal(11.5, t.Setup.PlayerY);
        Assert.Equal(6.5, t.Setup.PlayerZ);
        Assert.Equal(-60, t.Setup.PitchDegrees);
        Assert.Equal(2, t.Setup.Blocks.Count);
    }

    // ---- 前の撮影との比較・新しい画素の期待値・water_time ----

    private static string TwoSnaps(string secondExpectJson, string firstName = "a", string secondName = "b") =>
        "{\"name\":\"n\",\"steps\":[{\"snap\":\"" + firstName + "\",\"expect\":[{\"look_block\":null}]},"
        + "{\"snap\":\"" + secondName + "\",\"expect\":[" + secondExpectJson + "]}]}";

    [Fact]
    public void Parse_FrameDiffRatio()
    {
        var s = ScenarioJson.Parse(TwoSnaps("{\"frame_diff_ratio\":{\"against\":\"a\",\"region\":[0,0,1,0.5],\"tolerance\":5,\"min\":0.1,\"max\":0.9}}"), out var error);
        Assert.Equal("", error);
        var snap = Assert.IsType<SnapStep>(s!.Steps[1]);
        var f = Assert.IsType<FrameDiffRatioExpect>(snap.Expect[0]);
        Assert.Equal("a", f.Against);
        Assert.Equal(new double[] { 0, 0, 1, 0.5 }, f.Region);
        Assert.Equal(5, f.Tolerance);
        Assert.Equal(0.1, f.Min);
        Assert.Equal(0.9, f.Max);
    }

    [Fact]
    public void Parse_FrameDiffRatio_DefaultTolerance_IsThree()
    {
        var s = ScenarioJson.Parse(TwoSnaps("{\"frame_diff_ratio\":{\"against\":\"a\",\"region\":[0,0,1,1],\"min\":0.5}}"), out var error);
        Assert.Equal("", error);
        var f = Assert.IsType<FrameDiffRatioExpect>(Assert.IsType<SnapStep>(s!.Steps[1]).Expect[0]);
        Assert.Equal(3, f.Tolerance);
        Assert.Null(f.Max);
    }

    [Fact]
    public void Parse_FrameDiffRatio_MinAndMaxMissing_Fails()
    {
        var s = ScenarioJson.Parse(TwoSnaps("{\"frame_diff_ratio\":{\"against\":\"a\",\"region\":[0,0,1,1]}}"), out var error);
        Assert.Null(s);
        Assert.Contains("frame_diff_ratio", error);
        Assert.Contains("min と max の少なくとも一方が必要です", error);
    }

    [Fact]
    public void Parse_FrameDiffRatio_AgainstMissing_Fails()
    {
        var s = ScenarioJson.Parse(TwoSnaps("{\"frame_diff_ratio\":{\"region\":[0,0,1,1],\"min\":0.5}}"), out var error);
        Assert.Null(s);
        Assert.Contains("against がありません", error);
    }

    [Fact]
    public void Parse_FrameDiffRatio_AgainstSameSnap_Fails()
    {
        // 自分自身は「この撮影より前」ではないので誤り
        var s = ScenarioJson.Parse(TwoSnaps("{\"frame_diff_ratio\":{\"against\":\"b\",\"region\":[0,0,1,1],\"min\":0.5}}"), out var error);
        Assert.Null(s);
        Assert.Contains("steps[1]", error);
        Assert.Contains("前に撮ったスナップ", error);
    }

    [Fact]
    public void Parse_FrameDiffRatio_AgainstLaterSnap_Fails()
    {
        // 先の snap で後ろの撮影 c を参照しているので誤り
        const string json = "{\"name\":\"n\",\"steps\":["
            + "{\"snap\":\"a\",\"expect\":[{\"frame_diff_ratio\":{\"against\":\"c\",\"region\":[0,0,1,1],\"min\":0.5}}]},"
            + "{\"snap\":\"c\",\"expect\":[{\"look_block\":null}]}]}";
        var s = ScenarioJson.Parse(json, out var error);
        Assert.Null(s);
        Assert.Contains("steps[0]", error);
        Assert.Contains("前に撮ったスナップ", error);
    }

    [Fact]
    public void Parse_FrameDiffRatio_AgainstUnknownName_Fails()
    {
        var s = ScenarioJson.Parse(TwoSnaps("{\"frame_diff_ratio\":{\"against\":\"zz\",\"region\":[0,0,1,1],\"min\":0.5}}"), out var error);
        Assert.Null(s);
        Assert.Contains("前に撮ったスナップ", error);
        Assert.Contains("zz", error);
    }

    [Fact]
    public void Parse_FrameDiffRatio_ToleranceOutOfRange_Fails()
    {
        var s = ScenarioJson.Parse(TwoSnaps("{\"frame_diff_ratio\":{\"against\":\"a\",\"region\":[0,0,1,1],\"tolerance\":256,\"min\":0.5}}"), out var error);
        Assert.Null(s);
        Assert.Contains("tolerance", error);
    }

    [Fact]
    public void Parse_FrameDiffRatio_RegionOutOfRange_Fails()
    {
        var s = ScenarioJson.Parse(TwoSnaps("{\"frame_diff_ratio\":{\"against\":\"a\",\"region\":[0,0,1.5,1],\"min\":0.5}}"), out var error);
        Assert.Null(s);
        Assert.Contains("region", error);
        Assert.Contains("0〜1", error);
    }

    [Fact]
    public void Parse_FrameDiffRatio_RegionReversed_Fails()
    {
        var s = ScenarioJson.Parse(TwoSnaps("{\"frame_diff_ratio\":{\"against\":\"a\",\"region\":[0.6,0,0.2,1],\"min\":0.5}}"), out var error);
        Assert.Null(s);
        Assert.Contains("region", error);
    }

    [Fact]
    public void Parse_PointFoamBrightness()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"point_foam_brightness\":{\"shore\":[1,2,3],\"center\":[4,5,6],\"min_delta\":12}}"), out var error);
        Assert.Equal("", error);
        var snap = Assert.IsType<SnapStep>(s!.Steps[0]);
        Assert.Equal(new PointFoamBrightnessExpect(new WorldPoint(1, 2, 3), new WorldPoint(4, 5, 6), 12), snap.Expect[0]);
    }

    [Fact]
    public void Parse_PointFoamBrightness_CenterMissing_Fails()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"point_foam_brightness\":{\"shore\":[1,2,3],\"min_delta\":12}}"), out var error);
        Assert.Null(s);
        Assert.Contains("point_foam_brightness", error);
        Assert.Contains("center がありません", error);
    }

    [Fact]
    public void Parse_PointColorDistance()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"point_color_distance\":{\"a\":[1,2,3],\"b\":[4,5,6],\"min\":10}}"), out var error);
        Assert.Equal("", error);
        var snap = Assert.IsType<SnapStep>(s!.Steps[0]);
        Assert.Equal(new PointColorDistanceExpect(new WorldPoint(1, 2, 3), new WorldPoint(4, 5, 6), 10, null), snap.Expect[0]);
    }

    [Fact]
    public void Parse_PointColorDistance_MinAndMaxMissing_Fails()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"point_color_distance\":{\"a\":[1,2,3],\"b\":[4,5,6]}}"), out var error);
        Assert.Null(s);
        Assert.Contains("point_color_distance", error);
        Assert.Contains("min と max の少なくとも一方が必要です", error);
    }

    [Fact]
    public void Parse_PointBlueRedDelta()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"point_blue_red_delta\":{\"a\":[1,2,3],\"b\":[4,5,6],\"min_delta\":30}}"), out var error);
        Assert.Equal("", error);
        var snap = Assert.IsType<SnapStep>(s!.Steps[0]);
        Assert.Equal(new PointBlueRedDeltaExpect(new WorldPoint(1, 2, 3), new WorldPoint(4, 5, 6), 30), snap.Expect[0]);
    }

    [Fact]
    public void Parse_PointBlueRedDelta_MinDeltaMissing_Fails()
    {
        var s = ScenarioJson.Parse(SnapWith("{\"point_blue_red_delta\":{\"a\":[1,2,3],\"b\":[4,5,6]}}"), out var error);
        Assert.Null(s);
        Assert.Contains("min_delta がありません", error);
    }

    [Fact]
    public void Parse_WaterTime_ReadAndDefaultsToNull()
    {
        var s = ScenarioJson.Parse("{\"name\":\"n\",\"steps\":[{\"snap\":\"a\",\"water_time\":12.5,\"expect\":[{\"look_block\":null}]},"
            + "{\"snap\":\"b\",\"expect\":[{\"look_block\":null}]}]}", out var error);
        Assert.Equal("", error);
        Assert.Equal(12.5, Assert.IsType<SnapStep>(s!.Steps[0]).WaterTime);
        Assert.Null(Assert.IsType<SnapStep>(s.Steps[1]).WaterTime);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("1000.5")]
    public void Parse_WaterTime_OutOfRange_Fails(string value)
    {
        var s = ScenarioJson.Parse("{\"name\":\"n\",\"steps\":[{\"snap\":\"a\",\"water_time\":" + value + ",\"expect\":[{\"look_block\":null}]}]}", out var error);
        Assert.Null(s);
        Assert.Contains("water_time", error);
        Assert.Contains("0〜1000", error);
    }

    [Fact]
    public void Parse_FloorTerrainOne_SetsTerrainOne()
    {
        var s = ScenarioJson.Parse("{\"name\":\"n\",\"setup\":{\"floor\":\"terrain-1\"},\"steps\":[{\"snap\":\"a\",\"expect\":[{\"look_block\":null}]}]}", out var error);

        Assert.Equal("", error);
        Assert.True(s!.Setup.TerrainOne);
        Assert.False(s.Setup.NoFloor);
    }

    [Fact]
    public void Parse_FloorTerrainTwo_SetsTerrainOneAndTerrainTwo()
    {
        var s = ScenarioJson.Parse("{\"name\":\"n\",\"setup\":{\"floor\":\"terrain-2\"},\"steps\":[{\"snap\":\"a\",\"expect\":[{\"look_block\":null}]}]}", out var error);

        Assert.Equal("", error);
        Assert.True(s!.Setup.TerrainOne);
        Assert.True(s.Setup.TerrainTwo);
        Assert.False(s.Setup.NoFloor);
    }

    [Fact]
    public void Parse_FloorUnknown_Fails()
    {
        var s = ScenarioJson.Parse("{\"name\":\"n\",\"setup\":{\"floor\":\"x\"},\"steps\":[{\"snap\":\"a\",\"expect\":[{\"look_block\":null}]}]}", out var error);

        Assert.Null(s);
        Assert.Contains("setup.floor", error);
        Assert.Contains("\"terrain-2\"", error);
    }

    [Fact]
    public void Parse_FloorNone_SetsOnlyNoFloor()
    {
        var s = ScenarioJson.Parse("{\"name\":\"n\",\"setup\":{\"floor\":\"none\"},\"steps\":[{\"snap\":\"a\",\"expect\":[{\"look_block\":null}]}]}", out var error);

        Assert.Equal("", error);
        Assert.True(s!.Setup.NoFloor);
        Assert.False(s.Setup.TerrainOne);
    }

    [Fact]
    public void Parse_FloorOmitted_SetsNeither()
    {
        var s = ScenarioJson.Parse("{\"name\":\"n\",\"steps\":[{\"snap\":\"a\",\"expect\":[{\"look_block\":null}]}]}", out var error);

        Assert.Equal("", error);
        Assert.False(s!.Setup.NoFloor);
        Assert.False(s.Setup.TerrainOne);
    }
}
