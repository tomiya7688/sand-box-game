using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// #46: 上限の値は揃えないと決めた（docs/superpowers/specs/2026-12-26-command-dsl-stage2.md の §7 判断）。
/// 値を変えるときは、仕様書の判断も一緒に変える。ここでは各値が決めたとおりであることを固定する。
/// </summary>
public class LimitValuesDecisionTests
{
    [Fact]
    public void FillVolumeLimit_IsThe32768RangeLimit()
    {
        Assert.Equal(32768, FillLimits.MaxVolume);
    }

    [Fact]
    public void StructureCellLimit_IsThe4096CellLimit()
    {
        Assert.Equal(4096, StructureLimits.MaxCells);
    }

    [Fact]
    public void FillVolumeLimit_IsSeparateFromStructureCellLimit()
    {
        // 範囲 fill（32768）は構造テンプレートの上限（4096 セル）とは別の値。揃えていないことを固定する。
        Assert.NotEqual(StructureLimits.MaxCells, FillLimits.MaxVolume);
    }
}
