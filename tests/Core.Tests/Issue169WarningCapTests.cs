using SandBox.Core;
using Xunit;

namespace Core.Tests;

// #169: 警告は同じ文を 1 行にまとめ、一覧は上限（LoadReport.MaxWarnings）までにする。
public class Issue169WarningCapTests
{
    [Fact]
    public void SameMessage_IsAggregatedIntoOneLineWithCount()
    {
        var report = new LoadReport();
        for (int i = 0; i < 3; i++) report.Warn("同じ警告");
        report.Warn("別の警告");

        Assert.Equal(new[] { "同じ警告（同じ警告 3 件）", "別の警告" }, report.Warnings);
        Assert.Equal(2, report.DistinctCount);
        Assert.Equal(0, report.OmittedCount);
    }

    [Fact]
    public void DistinctWarnings_AreCappedAndOmissionIsSaidOnce()
    {
        var report = new LoadReport();
        for (int i = 0; i < LoadReport.MaxWarnings + 50; i++) report.Warn($"ファイル {i}: 不正");

        var list = report.Warnings;
        Assert.Equal(LoadReport.MaxWarnings + 1, list.Count);
        Assert.Equal("ファイル 0: 不正", list[0]);
        Assert.Equal($"ほか 50 件の警告は省略した（一覧は {LoadReport.MaxWarnings} 件まで）", list[^1]);
        Assert.Equal(50, report.OmittedCount);
    }

    [Fact]
    public void RepeatOfOmittedMessage_StillCountsAsOmitted()
    {
        var report = new LoadReport();
        for (int i = 0; i < LoadReport.MaxWarnings; i++) report.Warn($"行 {i}");
        report.Warn("上限の後の文");
        report.Warn("上限の後の文");

        Assert.Equal(2, report.OmittedCount);
        Assert.Equal($"ほか 2 件の警告は省略した（一覧は {LoadReport.MaxWarnings} 件まで）", report.Warnings[^1]);
    }

    [Fact]
    public void AtCapExactly_NothingIsOmitted()
    {
        var report = new LoadReport();
        for (int i = 0; i < LoadReport.MaxWarnings; i++) report.Warn($"行 {i}");

        Assert.Equal(LoadReport.MaxWarnings, report.Warnings.Count);
        Assert.Equal(0, report.OmittedCount);
    }
}
