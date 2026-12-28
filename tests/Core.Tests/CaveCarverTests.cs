using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 洞窟の掘る判定（docs/superpowers/specs/2026-12-26-cave-generation-design.md §2・§3・§5）。
/// 地表の高さは呼び出し側が渡す（3×3 の最小値）。ゲームへの接続はまだ無い。
/// </summary>
public class CaveCarverTests
{
    private static readonly string[] SpecCarveList = { "base:stone", "base:dirt", "base:grass" };

    /// <summary>掘る前のブロックの種類を受け取り、§3 の一覧に入っていて、かつ IsCarved が真のときだけ掘る。</summary>
    private static bool Carved(string preCarveKind, int seed, int x, int y, int z, int surface, bool entrance)
        => CaveCarver.CanCarve(preCarveKind, SpecCarveList) && CaveCarver.IsCarved(seed, x, y, z, surface, entrance);

    private static readonly int[] Seeds = { 1, 42, -7, 123456 };

    [Fact]
    public void Y0_IsNeverCarved_ForAnyXZ()
    {
        foreach (var seed in Seeds)
        for (var x = -40; x <= 40; x++)
        for (var z = -40; z <= 40; z++)
        {
            Assert.False(CaveCarver.IsCarved(seed, x, 0, z, 60, false));
            Assert.False(CaveCarver.IsCarved(seed, x, 0, z, 60, true));
        }
    }

    [Fact]
    public void SurfaceColumn_IsNotCarved_UnlessEntrance()
    {
        const int surface = 60;
        foreach (var seed in Seeds)
        for (var x = -40; x <= 40; x++)
        for (var z = -40; z <= 40; z++)
        {
            // 地表の高さ付近（地表を含む 5 段）は、入口でなければ掘らない。
            for (var y = surface - 4; y <= surface + 2; y++)
            {
                Assert.False(CaveCarver.IsCarved(seed, x, y, z, surface, false));
            }
        }
    }

    [Fact]
    public void SurfaceColumn_CanBeCarved_WhenEntrance()
    {
        // 入口の列では、地表の段まで掘れることを、少なくとも 1 か所で確かめる。
        const int surface = 60;
        var found = false;
        for (var x = -200; x <= 200 && !found; x++)
        for (var z = -200; z <= 200 && !found; z++)
        {
            found = CaveCarver.IsCarved(1, x, surface, z, surface, true);
        }

        Assert.True(found);
    }

    [Fact]
    public void IsCarved_IsDeterministic_ForSameInputs()
    {
        foreach (var seed in Seeds)
        for (var x = -20; x <= 20; x += 3)
        for (var y = 1; y <= 80; y += 5)
        for (var z = -20; z <= 20; z += 3)
        {
            var first = CaveCarver.IsCarved(seed, x, y, z, 60, false);
            var second = CaveCarver.IsCarved(seed, x, y, z, 60, false);
            Assert.Equal(first, second);
        }
    }

    [Fact]
    public void IsCarved_DoesNotDependOnCallOrder()
    {
        // 同じ入力は、呼ぶ順番が違っても同じ答えになる。
        var forward = new List<bool>();
        for (var x = -10; x <= 10; x++) forward.Add(CaveCarver.IsCarved(9, x, 20, 5, 50, false));

        var backward = new bool[21];
        for (var x = 10; x >= -10; x--) backward[x + 10] = CaveCarver.IsCarved(9, x, 20, 5, 50, false);

        Assert.Equal(forward, backward);
    }

    [Theory]
    [InlineData("base:stone", true)]
    [InlineData("base:dirt", true)]
    [InlineData("base:grass", true)]
    [InlineData("base:sand", false)]
    [InlineData("base:water", false)]
    [InlineData("base:air", false)]
    [InlineData("mod:unknown", false)]
    public void OnlyListedKinds_AreCarvable(string kind, bool expected)
    {
        Assert.Equal(expected, CaveCarver.CanCarve(kind, SpecCarveList));
    }

    [Fact]
    public void CarvedFraction_IsBetween3And15Percent_ForThreeSeeds()
    {
        // §5: 3 つのシードで、掘れる範囲（MinY ≤ y ≤ 地表 − SurfaceMargin）の 3〜15% が空洞になる。
        const int surface = 60;
        const int ceiling = surface - CaveCarver.SurfaceMargin;
        int[] specSeeds = { 1, 42, 123456 };

        foreach (var seed in specSeeds)
        {
            long total = 0;
            long carved = 0;
            for (var x = -48; x < 48; x += 2)
            for (var z = -48; z < 48; z += 2)
            for (var y = CaveCarver.MinY; y <= ceiling; y++)
            {
                total++;
                if (CaveCarver.IsCarved(seed, x, y, z, surface, false)) carved++;
            }

            var fraction = (double)carved / total;
            Assert.InRange(fraction, 0.03, 0.15);
        }
    }

    [Fact]
    public void UnlistedKind_IsNeverCarved_EvenWhereDensityIsHigh()
    {
        const int surface = 60;
        for (var x = -60; x <= 60; x++)
        for (var y = 6; y <= 40; y++)
        {
            if (!CaveCarver.IsCarved(1, x, y, 3, surface, false)) continue;

            Assert.False(Carved("base:sand", 1, x, y, 3, surface, false));
            Assert.False(Carved("base:water", 1, x, y, 3, surface, false));
            Assert.True(Carved("base:stone", 1, x, y, 3, surface, false));
        }
    }

    [Fact]
    public void Issue316_CarvesOnlyInHeightBand_NoSurfaceEntrance()
    {
        // #316: 掘るのは MinY ≤ y ≤ 地表 − SurfaceMargin の範囲だけ。入口でない列は地表まで掘らない。
        const int surface = 60;
        int[] issueSeeds = { 1, 42, 123456 };
        var carvedSomewhere = 0;

        foreach (var seed in issueSeeds)
        for (var x = -48; x <= 46; x += 2)
        for (var z = -48; z <= 46; z += 2)
        {
            Assert.False(CaveCarver.IsCarved(seed, x, 4, z, surface, false));
            Assert.False(CaveCarver.IsCarved(seed, x, 56, z, surface, false));

            for (var y = 5; y <= 55; y++)
            {
                if (CaveCarver.IsCarved(seed, x, y, z, surface, false)) carvedSomewhere++;
            }
        }

        Assert.True(carvedSomewhere > 0);
    }
}
