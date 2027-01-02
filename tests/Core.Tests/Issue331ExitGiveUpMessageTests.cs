using System.IO;
using SandBox.Core;
using Xunit;

namespace Core.Tests;

// Issue #331: 終了時の保存で連続失敗の上限に達しても、未保存が失われることと閉じ方を画面の文に出す。
public class Issue331ExitGiveUpMessageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sb331_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void ExitSave_ReachingFailureLimit_StillSaysHowToCloseAndThatChangesAreLost()
    {
        var reg = new BlockRegistry();
        var world = new World(reg);
        var chunk = new Chunk(new ChunkPos(0, 0)) { SaveDirty = true };
        world.AddChunk(chunk);
        var save = new WorldSaveService(_dir, _ => throw new IOException("injected"));
        var runner = new AutosaveRunner();
        for (int i = 0; i < AutosaveRunner.DefaultMaxConsecutiveFailures - 1; i++)
            runner.Run(world, save, reg, int.MaxValue);

        var result = runner.Run(world, save, reg, int.MaxValue, retryGaveUp: true);

        Assert.Equal(new[] { chunk.Pos }, result.GaveUp);
        Assert.Contains("終了時の保存に失敗した", result.Message);
        Assert.Contains("もう一度閉じると終了する", result.Message);
        Assert.DoesNotContain("保存を諦めた", result.Message);
    }
}
