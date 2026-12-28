using SandBox.Core;
using Xunit;

namespace Core.Tests;

/// <summary>
/// 昼夜の時刻の進行（DayCycle.Advance）と、world.json への保存（WorldTime）。
/// 進行は DayLength で折り返し、負の値は IsNight と同じく 0..DayLength-1 に丸めて進める。
/// </summary>
public class DayCycleAdvanceTests
{
    private static string TempPath() => Path.Combine(Path.GetTempPath(), "sbwt_" + Guid.NewGuid() + ".json");

    [Fact]
    public void Advance_WrapsAtDayLength()
    {
        var day = new DayCycle();
        day.Advance(DayCycle.DayLength);
        Assert.Equal(0, day.TimeOfDay);
    }

    [Fact]
    public void Advance_NightAfterHalfDay()
    {
        var day = new DayCycle();
        day.Advance(12000);
        Assert.Equal(12000, day.TimeOfDay);
        Assert.True(DayCycle.IsNight(day.TimeOfDay));
    }

    [Fact]
    public void Advance_NegativeWrapsLikeIsNight()
    {
        var day = new DayCycle();
        day.Advance(-1);
        Assert.Equal(DayCycle.DayLength - 1, day.TimeOfDay);
    }

    [Fact]
    public void WorldTime_SaveLoadRoundTrips()
    {
        var path = TempPath();
        try
        {
            var info = new WorldInfo(42, 1, 2, 3, 100, WorldTime: 12345);
            Assert.True(WorldInfoStore.Save(path, info).Ok);
            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            Assert.Equal(12345, loaded.Info!.WorldTime);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void WorldTime_AbsentFieldLoadsAsZero()
    {
        var path = TempPath();
        try
        {
            File.WriteAllText(path, """{"Seed":42,"PlayerX":1,"PlayerY":2,"PlayerZ":3,"TickCount":100}""");
            var loaded = WorldInfoStore.Load(path);
            Assert.Equal(WorldInfoLoadStatus.Ok, loaded.Status);
            Assert.Equal(0, loaded.Info!.WorldTime);
        }
        finally { File.Delete(path); }
    }
}
