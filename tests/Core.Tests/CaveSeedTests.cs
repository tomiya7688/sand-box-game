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
            if (CaveCarver.IsCarved(seedA, x, y, z, 60, false) != CaveCarver.IsCarved(seedB, x, y, z, 60, false))
                differences++;
        }

        Assert.True(differences > 0, "上位 32 ビットだけ違うシードで、掘る結果が 1 か所も変わらなかった");
    }
}
