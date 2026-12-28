// terrain-1 の実測: Debug ビルドの dotnet test で 256 チャンク平均 0.693 ms（Release と Godot 実機は未測定）。
using System.Diagnostics;
using System.IO;
using SandBox.Core;
using Xunit;
using Xunit.Abstractions;

namespace Core.Tests;

// 時間計測を他のテストクラスと並列に走らせないための collection。並列で走ると生成が約 32 ms まで遅くなるため、単独で走らせる。
[CollectionDefinition("terrain-timing", DisableParallelization = true)]
public sealed class TerrainTimingCollection { }

// terrain-1 の 1 チャンク生成時間の歯止め（設計 §3 の目標は 3 ms）。
// 実データ mods/base で作り、遅い環境で落ちない上限（30 ms＝目標の 10 倍）だけを確かめる。達成の判定ではない。
[Collection("terrain-timing")]
public class TerrainOneTimingTests : IDisposable
{
    private const long Seed = 12345;
    private const double GuardMs = 30.0;

    private readonly ITestOutputHelper _out;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "terrainonetiming_" + Guid.NewGuid().ToString("N"));

    public TerrainOneTimingTests(ITestOutputHelper output) => _out = output;

    public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

    [Theory]
    [InlineData("terrain-1")]
    [InlineData("terrain-2")]
    public void RealData_AverageChunkGeneration_StaysUnderGuard(string version)
    {
        var root = Path.Combine(_root, "real");
        CopyDir(Path.Combine(RealModsRoot(), "base"), Path.Combine(root, "base"));
        var report = new LoadReport();
        var blocks = new BlockRegistry();
        var loader = new ModLoader(blocks, new ItemRegistry(), report, new BehaviorRegistry(),
            new AnimationRegistry(), new StructureLibrary(), new BiomeRegistry());
        loader.LoadMods(root);
        Assert.Empty(report.Warnings);

        var warnings = new List<string>();
        var start = TerrainOneStart.Create(blocks, loader.Biomes, loader.WorldGen, loader.Ores, Seed, null, warnings, version);
        Assert.Empty(warnings);
        var generator = start.Generator;

        // 初回の JIT とキャッシュを外すため、1 チャンクを捨てて温める
        generator.Generate(new ChunkPos(0, 0), Seed);

        const int side = 16; // -8..7 の 16×16 = 256 チャンク
        var sw = Stopwatch.StartNew();
        for (int cx = -8; cx < 8; cx++)
            for (int cz = -8; cz < 8; cz++)
                generator.Generate(new ChunkPos(cx, cz), Seed);
        sw.Stop();

        double average = sw.Elapsed.TotalMilliseconds / (side * side);
        _out.WriteLine($"{version} 平均 {average:F3} ms/チャンク（{side * side} チャンク、目標 3 ms、歯止め {GuardMs} ms）");
        Assert.True(average < GuardMs, $"平均 {average:F3} ms が歯止め {GuardMs} ms を超えた");
    }

    private static string RealModsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "mods");
    }

    private static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)));
        foreach (var d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
    }
}
