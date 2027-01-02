namespace SandBox.Core;

/// <summary>
/// 光るブロックからの明るさ。光は 6 方向へ 1 マスごとに 1 ずつ弱まり、不透明な立方体は通らない。
/// 保存せず、チャンクのメッシュを作るたびに計算する（Issue #70）。
/// </summary>
public sealed class BlockLight
{
    /// <summary>光の強さの上限。</summary>
    public const int Max = 15;

    // 光の色（暖かい橙）。面の色に掛ける
    private static readonly Color32 Warm = new(255, 150, 60);

    private static readonly (int X, int Y, int Z)[] Directions =
        { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) };

    private readonly Dictionary<WorldPos, int> _levels = new();

    /// <summary>そのマスの明るさ（0〜15）。</summary>
    public int At(WorldPos p) => _levels.TryGetValue(p, out var level) ? level : 0;

    /// <summary>光をさえぎるブロック（不透明で、形が無く、液体でない）なら真。</summary>
    public static bool Blocks(BlockDefinition d) => d.IsOpaque && d.Shape is null && !d.Liquid;

    /// <summary>面の色に光の色と明るさ (level/15)² を掛けた、加算する色。2 乗にするのは、光源の近くだけが明るく見えるように。</summary>
    public static Color32 Tint(Color32 face, int level) => new(
        Scale(face.R, Warm.R, level), Scale(face.G, Warm.G, level), Scale(face.B, Warm.B, level));

    private static byte Scale(byte face, byte warm, int level) => (byte)(face * warm * level * level / (255 * Max * Max));

    /// <summary>chunk の面に届く光を求める。hiddenCells のマスは空気として扱う。</summary>
    public static BlockLight Compute(World world, ChunkPos chunk, BlockRegistry registry, IReadOnlySet<WorldPos> hiddenCells)
    {
        var light = new BlockLight();
        if (!registry.HasLightSources) return light;

        var byLevel = new List<WorldPos>[Max + 1];
        for (int i = 0; i <= Max; i++) byLevel[i] = new List<WorldPos>();

        var origin = chunk.ToWorldOrigin();
        foreach (var p in world.LightSourcesAround(chunk))
        {
            if (hiddenCells.Contains(p)) continue;
            int level = registry.GetOrMissing(world.GetBlock(p)).Light;
            // チャンク（と 1 マス外の、面が向くマス）に届かない光源は広げない
            int away = Distance(p.X, origin.X - 1, origin.X + Chunk.SizeXZ) + Distance(p.Z, origin.Z - 1, origin.Z + Chunk.SizeXZ);
            if (level <= away) continue;
            light._levels[p] = level;
            byLevel[level].Add(p);
        }

        // 強い順に広げるので、各マスは最初に入った値が最大
        for (int level = Max; level > 1; level--)
        {
            foreach (var p in byLevel[level])
            {
                foreach (var (dx, dy, dz) in Directions)
                {
                    var n = new WorldPos(p.X + dx, p.Y + dy, p.Z + dz);
                    if (light.At(n) >= level - 1) continue;
                    if (!hiddenCells.Contains(n) && Blocks(registry.GetOrMissing(world.GetBlock(n)))) continue;
                    light._levels[n] = level - 1;
                    byLevel[level - 1].Add(n);
                }
            }
        }
        return light;
    }

    private static int Distance(int v, int min, int max) => v < min ? min - v : v > max ? v - max : 0;
}
