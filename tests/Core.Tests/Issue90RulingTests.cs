using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>Issue #90 の判断（Ruling）の記録。
/// - 座標の上限は ±3e7 のまま据え置く（2^24 に下げない）。2^24 を超える所では float の丸めで 1 ブロックずれうると受け入れる
///   （理由: 上限を下げると、今ある 1.6e7〜3e7 の座標を持つ world.json が読めなくなる。費用が大きい）。記録は VoxelRaycastFloatOriginTests。
/// - Seed は long の任意の値を受け入れる（既定の範囲検査は要らない。Seed は乱数の種で、値に意味の上限は無い）。
/// - TickCount は負だけ拒否し、上限は設けない（60 tick/秒でも long の最大値に届くのに数億年かかる）。
/// </summary>
public class Issue90RulingTests
{
    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbtest_" + Guid.NewGuid() + ".json");

    [Theory]
    [InlineData("-9223372036854775808")]
    [InlineData("9223372036854775807")]
    public void WorldInfo_SeedAtLongExtremes_IsAccepted(string seed)
    {
        var path = TempPath();
        string? backup = null;
        try
        {
            File.WriteAllText(path, $"{{\"Seed\":{seed},\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":0}}");
            var r = WorldInfoStore.Load(path);
            backup = r.BackupPath;
            Assert.Equal(WorldInfoLoadStatus.Ok, r.Status);
            Assert.Equal(long.Parse(seed), r.Info!.Seed);
        }
        finally
        {
            File.Delete(path);
            if (backup != null) File.Delete(backup);
        }
    }

    [Fact]
    public void WorldInfo_TickCountAtLongMax_IsAccepted()
    {
        var path = TempPath();
        string? backup = null;
        try
        {
            File.WriteAllText(path, $"{{\"Seed\":42,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":{long.MaxValue}}}");
            var r = WorldInfoStore.Load(path);
            backup = r.BackupPath;
            Assert.Equal(WorldInfoLoadStatus.Ok, r.Status);
            Assert.Equal(long.MaxValue, r.Info!.TickCount);
        }
        finally
        {
            File.Delete(path);
            if (backup != null) File.Delete(backup);
        }
    }

    [Fact]
    public void WorldInfo_NegativeTickCount_IsUnreadable()
    {
        var path = TempPath();
        string? backup = null;
        try
        {
            File.WriteAllText(path, "{\"Seed\":42,\"PlayerX\":0,\"PlayerY\":0,\"PlayerZ\":0,\"TickCount\":-1}");
            var r = WorldInfoStore.Load(path);
            backup = r.BackupPath;
            Assert.Equal(WorldInfoLoadStatus.Unreadable, r.Status);
        }
        finally
        {
            File.Delete(path);
            if (backup != null) File.Delete(backup);
        }
    }
}
