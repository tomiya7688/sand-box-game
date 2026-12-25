using SandBox.Core;

namespace Core.Tests;

/// <summary>JSON だけで新しいブロックを足せることを確かめる（C# の変更なし。名前空間は mod フォルダ名）。</summary>
public class ModOnlyBlockTests
{
    [Fact]
    public void ModOnlyBlockLoads()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            var modsRoot = Path.Combine(root, "mods");
            var blocksDir = Path.Combine(modsRoot, "examplemod", "blocks");
            Directory.CreateDirectory(blocksDir);
            File.WriteAllText(Path.Combine(blocksDir, "ruby.json"),
                """{ "id": "examplemod:ruby", "opaque": true, "color": [200, 30, 60] }""");

            var report = new LoadReport();
            var blocks = new BlockRegistry();
            new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(), new AnimationRegistry())
                .LoadMods(modsRoot);

            Assert.Empty(report.Warnings);
            Assert.True(blocks.TryIdOf("examplemod:ruby", out var id), "examplemod:ruby が登録されていません");
            Assert.Equal(new Color32(200, 30, 60), blocks.Get(id).Color);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }
}
