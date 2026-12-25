using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 洞窟の掘る判定は、long のワールドシードの上位 32 ビットも使う。
/// 以前は int の引数で切り捨てられ、上位 32 ビットだけ違うシードが同じ洞窟になっていた。
/// </summary>
public class CaveSeedTests
{
    [Fact]
    public void SeedsDifferingOnlyAboveBit31_CarveDifferently()
    {
        const long seedA = 1L;
        const long seedB = 1L + (1L << 32);

        var differences = 0;
        for (var x = -40; x <= 40; x++)
        for (var y = CaveCarver.MinY; y <= 55; y++)
        for (var z = -40; z <= 40; z++)
        {
            if (IsCarvedWithSeed(seedA, x, y, z) != IsCarvedWithSeed(seedB, x, y, z))
                differences++;
        }

        Assert.True(differences > 0, "上位 32 ビットだけ違うシードで、掘る結果が 1 か所も変わらなかった");
    }

    /// <summary>
    /// IsCarved の seed 引数を、その時点の引数の型（int なら切り捨て後の値、long ならそのまま）で渡す。
    /// 旧 int の版でも新 long の版でも、同じテストがコンパイルでき、差は代入の結果として現れる。
    /// </summary>
    private static bool IsCarvedWithSeed(long seed, int x, int y, int z)
    {
        var method = typeof(CaveCarver).GetMethod(nameof(CaveCarver.IsCarved))!;
        var seedParameterType = method.GetParameters()[0].ParameterType;
        object seedArgument = seedParameterType == typeof(int) ? (object)(int)seed : seed;
        return (bool)method.Invoke(null, new object[] { seedArgument, x, y, z, 60, false })!;
    }
}
