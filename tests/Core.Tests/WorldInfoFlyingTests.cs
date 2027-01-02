using SandBox.Core;
using Xunit;

namespace Core.Tests;

// 飛行中かどうかの保存（#534）。古い world.json（欄なし）は歩行で読む。任意項目なので、null は既存の値を残す。
public class WorldInfoFlyingTests
{
    private static void WithPath(Action<string> test)
    {
        var dir = Directory.CreateTempSubdirectory("flying-").FullName;
        try
        {
            test(Path.Combine(dir, "world.json"));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Flying_RoundTrips_True()
    {
        WithPath(path =>
        {
            Assert.True(WorldInfoStore.Save(path, new WorldInfo(1, 0, 20, 0, 0, Flying: true)).Ok);

            Assert.True(WorldInfoStore.Load(path).Info!.Flying);
        });
    }

    [Fact]
    public void Flying_RoundTrips_False_Explicitly()
    {
        WithPath(path =>
        {
            Assert.True(WorldInfoStore.Save(path, new WorldInfo(1, 0, 20, 0, 0, Flying: false)).Ok);

            Assert.False(WorldInfoStore.Load(path).Info!.Flying);
        });
    }

    [Fact]
    public void OldFileWithoutFlying_LoadsAsNull()
    {
        WithPath(path =>
        {
            File.WriteAllText(path, "{\"Seed\":1,\"PlayerX\":0,\"PlayerY\":20,\"PlayerZ\":0,\"TickCount\":0}");

            var load = WorldInfoStore.Load(path);

            Assert.Equal(WorldInfoLoadStatus.Ok, load.Status);
            Assert.Null(load.Info!.Flying);
        });
    }

    [Fact]
    public void SaveWithNullFlying_KeepsExistingValue()
    {
        WithPath(path =>
        {
            Assert.True(WorldInfoStore.Save(path, new WorldInfo(1, 0, 20, 0, 0, Flying: true)).Ok);

            Assert.True(WorldInfoStore.Save(path, new WorldInfo(1, 0, 20, 0, 1)).Ok);

            Assert.True(WorldInfoStore.Load(path).Info!.Flying);
        });
    }
}
