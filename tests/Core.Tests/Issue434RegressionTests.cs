using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>Issue #434（地形 1 の接続のレビュー指摘）の回帰テスト。</summary>
public class Issue434RegressionTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sb434_" + Guid.NewGuid().ToString("N"));
    private string InfoPath => Path.Combine(_dir, "world.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    // 指摘 2: 退避ファイルが複数あるとき、案内は任意の 1 件ではなく最新の退避を選ぶ
    [Fact]
    public void WorldInfoLoad_MultipleCorruptBackups_PicksTheLatest()
    {
        Directory.CreateDirectory(_dir);
        // 列挙の順が時刻と一致しないよう、時刻を散らして 12 件作る
        for (int month = 1; month <= 12; month++)
            File.WriteAllText(InfoPath + $".corrupt-2026{month:00}15120000", $"backup {month}");

        var r = WorldInfoStore.Load(InfoPath);

        Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
        Assert.Equal(InfoPath + ".corrupt-20261215120000", r.BackupPath);
    }
}
