using SandBox.Core;

namespace Core.Tests;

// 先に読む mod のブロックが、後の mod で定義されたグループを when.neighbor_group で参照しても落ちないことを確かめる。
public class ModLoaderGroupOrderTests : IDisposable
{
    private readonly string _tmp = Path.Combine(Path.GetTempPath(), "modloader_grouporder_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tmp)) Directory.Delete(_tmp, true);
    }

    private void WriteBlock(string mod, string file, string json)
    {
        var dir = Path.Combine(_tmp, mod, "blocks");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, file), json);
    }

    [Fact]
    public void BlockInEarlierMod_ReferencingGroupDefinedInLaterMod_ResolvesWithoutWarning()
    {
        // aaa は名前順で先に読まれる。ga の腕は、bbb で定義される gb を参照する。
        WriteBlock("aaa", "a.json",
            "{\"id\":\"aaa:a\",\"color\":[1,2,3],\"shape\":{\"group\":\"ga\"," +
            "\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]}," +
            "\"arms\":[{\"when\":{\"neighbor_group\":\"gb\",\"dir\":\"north\"},\"min\":[0,0,0],\"max\":[1,1,0.5]}]}}");
        WriteBlock("bbb", "b.json",
            "{\"id\":\"bbb:b\",\"color\":[1,2,3],\"shape\":{\"group\":\"gb\"," +
            "\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]},\"arms\":[]}}");

        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        new ModLoader(blocks, items, report).LoadMods(_tmp);

        Assert.Empty(report.Warnings);
        Assert.True(blocks.TryIdOf("aaa:a", out _));
        Assert.True(blocks.TryIdOf("bbb:b", out _));
    }

    [Fact]
    public void ArmNamingGroupOfRejectedBlock_WarnsInArmsBlockFile()
    {
        // bbb:b は色の 999 で拒否される（group gb は JSON として読めるが、登録はされない）。
        // aaa:a の腕は gb を参照するが、gb を持つ登録済みブロックが無いので、aaa 側の警告が 1 件以上出る。
        WriteBlock("aaa", "a.json",
            "{\"id\":\"aaa:a\",\"color\":[1,2,3],\"shape\":{\"group\":\"ga\"," +
            "\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]}," +
            "\"arms\":[{\"when\":{\"neighbor_group\":\"gb\",\"dir\":\"north\"},\"min\":[0,0,0],\"max\":[1,1,0.5]}]}}");
        WriteBlock("bbb", "b.json",
            "{\"id\":\"bbb:b\",\"color\":[999,2,3],\"shape\":{\"group\":\"gb\"," +
            "\"center\":{\"min\":[0,0,0],\"max\":[1,1,1]},\"arms\":[]}}");

        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var items = new ItemRegistry();
        new ModLoader(blocks, items, report).LoadMods(_tmp);

        Assert.False(blocks.TryIdOf("bbb:b", out _));
        var armWarnings = report.Warnings
            .Where(w => w.Contains("gb") && w.Contains(Path.Combine("aaa", "blocks", "a.json")))
            .ToList();
        Assert.NotEmpty(armWarnings);
    }
}
