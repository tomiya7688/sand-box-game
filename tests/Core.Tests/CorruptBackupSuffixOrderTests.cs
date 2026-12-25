using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>同じ秒の退避（-n 付き）が 10 件以上あっても、最も大きい n の退避を案内することの回帰テスト。</summary>
public class CorruptBackupSuffixOrderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbbk_" + Guid.NewGuid().ToString("N"));
    private string InfoPath => Path.Combine(_dir, "world.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void FindCorruptBackup_TwelveBackupsInSameSecond_PicksHighestSuffix()
    {
        Directory.CreateDirectory(_dir);
        var now = new DateTime(2026, 12, 15, 12, 0, 0);
        // 同じ秒に 12 件作る: 名前は corrupt-20261215120000, -1, ..., -11
        for (int i = 0; i < 12; i++)
        {
            File.WriteAllText(InfoPath, "{ 壊れた json");
            WorldInfoStore.Load(InfoPath, now);
        }
        Assert.False(File.Exists(InfoPath));

        var r = WorldInfoStore.Load(InfoPath, now);

        Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
        // 序数順では -10 や -2 が -11 より後ろに来るので、数値で比べて -11 を選ぶ
        Assert.Equal(InfoPath + ".corrupt-20261215120000-11", r.BackupPath);
    }
}
