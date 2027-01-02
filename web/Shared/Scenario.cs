using System.Diagnostics;
using System.Globalization;
using SandBox.Core;

namespace SandBox.Web;

/// <summary>ブラウザ版とネイティブで同じ処理を測るための共通部分（#532 の試作）。規則は src/Core をそのまま使う。</summary>
public sealed class Scenario
{
    public const long Seed = 12345;
    public BlockRegistry Blocks { get; } = new();
    public LoadReport Report { get; } = new();
    public ModLoader Loader { get; }
    public TerrainOneStart Terrain { get; }
    // 開いたドアなどの動き（#534）。ネイティブ版と同じく mods の行動とアニメーションを読む
    public ItemRegistry Items { get; } = new();
    public BehaviorRegistry Behaviors { get; } = new();
    public AnimationRegistry Animations { get; } = new();

    public Scenario(string modsRoot)
    {
        Loader = new ModLoader(Blocks, Items, Report, Behaviors, Animations);
        Loader.LoadMods(modsRoot);
        var warnings = new List<string>();
        Terrain = TerrainOneStart.Create(Blocks, Loader.Biomes, Loader.WorldGen, Loader.Ores, Seed, null, warnings,
            WorldGenSelection.Terrain2);
    }

    /// <summary>(2r+1)^2 チャンクを生成する。</summary>
    public World Generate(int radius)
    {
        var world = new World(Blocks);
        for (int cz = -radius; cz <= radius; cz++)
        for (int cx = -radius; cx <= radius; cx++)
            world.AddChunk(Terrain.Generator.Generate(new ChunkPos(cx, cz), Seed));
        return world;
    }

    /// <summary>
    /// rounds 回くり返し、1 チャンクあたりの生成とメッシュの時間（ms）を返す。
    /// 生成は (2*radius+3)^2 枚、メッシュは隣がそろう内側の (2*radius+1)^2 枚。
    /// checksum はネイティブとブラウザで結果が同じことを確かめる値。
    /// </summary>
    public string Bench(int radius, int rounds)
    {
        var gen = new List<double>();
        var mesh = new List<double>();
        long vertices = 0, indices = 0;
        double sum = 0;
        var mesher = new ChunkMesher();
        for (int round = 0; round < rounds; round++)
        {
            var sw = Stopwatch.StartNew();
            var world = Generate(radius + 1);
            gen.Add(sw.Elapsed.TotalMilliseconds / ((2 * radius + 3) * (2 * radius + 3)));
            vertices = indices = 0;
            sum = 0;
            sw.Restart();
            var results = new List<MeshData>();
            for (int cz = -radius; cz <= radius; cz++)
            for (int cx = -radius; cx <= radius; cx++)
                results.Add(mesher.Build(world, new ChunkPos(cx, cz), Blocks));
            mesh.Add(sw.Elapsed.TotalMilliseconds / ((2 * radius + 1) * (2 * radius + 1)));
            foreach (var m in results)
            {
                vertices += m.Vertices.Count + m.Water.Vertices.Count;
                indices += m.Indices.Count;
                foreach (var v in m.Vertices) sum += v.X + v.Y * 3 + v.Z * 7;
                foreach (var c in m.Colors) sum += c.R + c.G + c.B;
            }
        }
        return string.Create(CultureInfo.InvariantCulture,
            $"{{\"genFirst\":{gen[0]:F3},\"genMedian\":{Median(gen):F3},\"meshFirst\":{mesh[0]:F3},\"meshMedian\":{Median(mesh):F3},") +
            string.Create(CultureInfo.InvariantCulture, $"\"vertices\":{vertices},\"indices\":{indices},\"checksum\":{sum:F1},\"warnings\":{Report.Warnings.Count}}}");
    }

    // 1 回目（JIT 前・コードの初回実行）を除いた中央値
    private static double Median(List<double> values)
    {
        var rest = values.Skip(values.Count > 1 ? 1 : 0).OrderBy(v => v).ToList();
        return rest[rest.Count / 2];
    }
}
