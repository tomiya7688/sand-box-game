using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class AutosaveRunnerTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "autosave_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    // 保存で必ず失敗するチャンク（状態名が上限を超える）と、成功するチャンクを作る
    private static (BlockRegistry reg, World world, Chunk good, Chunk bad) TwoChunks()
    {
        var reg = new BlockRegistry();
        reg.Register(new BlockDefinition("base:stone", true, new Color32(1, 1, 1)));
        var world = new World(reg);
        var bad = new Chunk(new ChunkPos(0, 0));
        var good = new Chunk(new ChunkPos(1, 0));
        world.AddChunk(bad);
        world.AddChunk(good);
        bad.SetBehaviorState(0, 0, 0, new BlockBehaviorState(new string('a', BehaviorDefinition.MaxStateNameBytes + 1), 0, false, 0));
        bad.SaveDirty = true;
        good.SaveDirty = true;
        return (reg, world, good, bad);
    }

    [Fact]
    public void OneFailure_ShowsOneLineMessageNamingTheChunk()
    {
        var (reg, world, _, bad) = TwoChunks();
        var result = new AutosaveRunner().Run(world, new WorldSaveService(_dir), reg, int.MaxValue);
        Assert.Equal(new[] { bad.Pos }, result.Failed.ToArray());
        Assert.NotNull(result.Message);
        Assert.Contains(bad.Pos.ToString(), result.Message);
        Assert.Contains("保存に失敗", result.Message);
        Assert.Contains("次回再試行", result.Message);
    }

    [Fact]
    public void FailingChunk_IsRetriedUntilLimit_ThenGivenUpAndNotAttemptedAgain()
    {
        var (reg, world, _, bad) = TwoChunks();
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();

        // 1〜4 回目の失敗は、まだ再試行する（通常の失敗の通知）
        for (int i = 1; i <= 4; i++)
        {
            var r = runner.Run(world, save, reg, int.MaxValue);
            Assert.Equal(new[] { bad.Pos }, r.Failed.ToArray());
            Assert.Empty(r.GaveUp);
            Assert.DoesNotContain("諦め", r.Message);
        }

        // 5 回目（上限）で諦める。明確な通知を出す
        var fifth = runner.Run(world, save, reg, int.MaxValue);
        Assert.Equal(new[] { bad.Pos }, fifth.GaveUp.ToArray());
        Assert.Contains("諦めた", fifth.Message);
        Assert.Contains("ディスクの空き", fifth.Message);

        // 以後は試さない（失敗の一覧にも入らず、通知も出ない）
        var sixth = runner.Run(world, save, reg, int.MaxValue);
        Assert.Empty(sixth.Failed);
        Assert.Empty(sixth.GaveUp);
        Assert.Null(sixth.Message);
        Assert.True(bad.SaveDirty);
    }

    [Fact]
    public void SuccessResetsTheFailureCount()
    {
        var (reg, world, _, bad) = TwoChunks();
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();
        for (int i = 0; i < 4; i++) runner.Run(world, save, reg, int.MaxValue);

        // 4 回失敗した後に成功すると、回数はリセットされる
        bad.SetBehaviorState(0, 0, 0, new BlockBehaviorState("ok", 0, false, 0));
        bad.SaveDirty = true;
        var saved = runner.Run(world, save, reg, int.MaxValue);
        Assert.Empty(saved.Failed);
        Assert.False(bad.SaveDirty);

        // 再び壊れても、次の 4 回は諦めない（リセットされているため）
        bad.SetBehaviorState(0, 0, 0, new BlockBehaviorState(new string('a', BehaviorDefinition.MaxStateNameBytes + 1), 0, false, 0));
        bad.SaveDirty = true;
        for (int i = 0; i < 4; i++)
        {
            var r = runner.Run(world, save, reg, int.MaxValue);
            Assert.Empty(r.GaveUp);
        }
        var fifth = runner.Run(world, save, reg, int.MaxValue);
        Assert.Equal(new[] { bad.Pos }, fifth.GaveUp.ToArray());
    }

    [Fact]
    public void ExitSave_RetriesGaveUpChunks_AndClearsThemWhenSaved()
    {
        var (reg, world, _, bad) = TwoChunks();
        var save = new WorldSaveService(_dir);
        var runner = new AutosaveRunner();
        for (int i = 0; i < 5; i++) runner.Run(world, save, reg, int.MaxValue);
        Assert.Equal(1, runner.GaveUpCount);

        // 終了時の保存は上限を無視して試す。失敗しても新たに諦めた扱いにはしない
        var exitFail = runner.Run(world, save, reg, int.MaxValue, retryGaveUp: true);
        Assert.Equal(new[] { bad.Pos }, exitFail.Failed.ToArray());
        Assert.Empty(exitFail.GaveUp);
        Assert.Equal(1, runner.GaveUpCount);

        // 直って保存できたら、諦めの記録も消える
        bad.SetBehaviorState(0, 0, 0, new BlockBehaviorState("ok", 0, false, 0));
        bad.SaveDirty = true;
        var exitOk = runner.Run(world, save, reg, int.MaxValue, retryGaveUp: true);
        Assert.Empty(exitOk.Failed);
        Assert.False(bad.SaveDirty);
        Assert.Equal(0, runner.GaveUpCount);
    }

    [Fact]
    public void ExitSave_WhenAChunkFails_ReportsTheFailureAsResultMessage()
    {
        var (reg, world, _, bad) = TwoChunks();
        var result = new AutosaveRunner().Run(world, new WorldSaveService(_dir), reg, int.MaxValue, retryGaveUp: true);

        // 終了時の失敗は握りつぶさず、結果の文として返す。終了後は再試行されないので、その旨を書く
        Assert.Equal(new[] { bad.Pos }, result.Failed.ToArray());
        Assert.NotNull(result.Message);
        Assert.Contains("終了時", result.Message);
        Assert.Contains(bad.Pos.ToString(), result.Message);
        Assert.Contains("もう一度閉じると終了する", result.Message);
        Assert.DoesNotContain("次回再試行", result.Message);
    }

    [Fact]
    public void ExitResult_WhenWorldInfoFails_IncludesTheWorldInfoFailureText()
    {
        var (reg, world, _, bad) = TwoChunks();
        var result = new AutosaveRunner().Run(world, new WorldSaveService(_dir), reg, int.MaxValue, retryGaveUp: true);

        // world.json の失敗の文は、チャンクの失敗の文に続けて結果に入る（Main はこの文を画面に出す）
        var message = AutosaveRunner.ResultMessage(result.Message, retryGaveUp: true, worldInfoFailed: true);
        Assert.Equal(result.Message + AutosaveRunner.WorldInfoExitFailureText, message);
        Assert.Contains("ワールド情報（world.json）の保存に失敗した。もう一度閉じると終了する。", message);
    }

    [Fact]
    public void ResultMessage_AddsWorldInfoFailureOnlyOnExit()
    {
        Assert.Equal(AutosaveRunner.WorldInfoExitFailureText, AutosaveRunner.ResultMessage(null, true, true));
        Assert.Null(AutosaveRunner.ResultMessage(null, false, true));
        Assert.Null(AutosaveRunner.ResultMessage(null, true, false));
        Assert.Equal("x", AutosaveRunner.ResultMessage("x", false, true));
    }

    // Issue #365: 終了時にチャンクの保存だけ失敗したとき、world.json は「保存に失敗した」ではなく「書かなかった」と伝える。
    [Fact]
    public void ExitResult_WhenOnlyChunkFails_SaysWorldInfoWasNotWritten_NotThatItFailed()
    {
        var (reg, world, _, bad) = TwoChunks();
        var result = new AutosaveRunner().Run(world, new WorldSaveService(_dir), reg, int.MaxValue, retryGaveUp: true);
        var worldInfo = WorldInfoStore.SaveAfterChunks(Path.Combine(_dir, "world.json"), new WorldInfo(42, 1, 2, 3, 100), result, 0);

        Assert.False(worldInfo.Ok);
        Assert.True(worldInfo.SkippedForChunks);
        var message = AutosaveRunner.ResultMessage(result.Message, retryGaveUp: true, worldInfoFailed: false, worldInfoSkipped: worldInfo.SkippedForChunks);
        Assert.Equal(result.Message + AutosaveRunner.WorldInfoSkippedExitText, message);
        Assert.DoesNotContain(AutosaveRunner.WorldInfoExitFailureText, message);
        Assert.DoesNotContain("保存に失敗", AutosaveRunner.WorldInfoSkippedExitText);
    }

    [Fact]
    public void ResultMessage_SkippedWorldInfoText_AppearsOnlyOnExit()
    {
        Assert.Equal(AutosaveRunner.WorldInfoSkippedExitText, AutosaveRunner.ResultMessage(null, true, false, true));
        Assert.Null(AutosaveRunner.ResultMessage(null, false, false, true));
        Assert.Null(AutosaveRunner.ResultMessage(null, true, false, false));
    }

    // Main.cs は Godot に依存して Core のテストから実行できないため、配線はソースの文で確かめる
    [Fact]
    public void Main_ReturnsTheResultMessageBuiltWithTheWorldInfoResult()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Godot", "Main.cs"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var source = File.ReadAllText(Path.Combine(dir.FullName, "src", "Godot", "Main.cs"));

        Assert.Contains("var worldInfo = SaveWorldInfo(result);", source);
        Assert.Contains("var final = AutosaveRunner.ResultMessage(message, retryGaveUp, worldInfo == WorldInfoSaveOutcome.Failed, worldInfo == WorldInfoSaveOutcome.Skipped);", source);
        Assert.Contains("return final;", source);
    }

    [Fact]
    public void GaveUpStatusText_ShowsCountAndDiskHint()
    {
        var text = AutosaveRunner.GaveUpStatusText(2);
        Assert.Contains("2", text);
        Assert.Contains("諦め", text);
        Assert.Contains("ディスクの空き", text);
    }

    [Fact]
    public void AllSaved_HasNoMessage()
    {
        var (reg, world, _, bad) = TwoChunks();
        bad.SetBehaviorState(0, 0, 0, new BlockBehaviorState("ok", 0, false, 0));
        var result = new AutosaveRunner().Run(world, new WorldSaveService(_dir), reg, int.MaxValue);
        Assert.Empty(result.Failed);
        Assert.Null(result.Message);
    }
}
