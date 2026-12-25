namespace SandBox.Core;

/// <summary>terrain-1: 平原 1 種の地形（docs/superpowers/specs/2026-12-26-world-generation-design.md §4・§5）。
/// 地表: 2D 値ノイズ（基準 64、振幅 8 → 56〜71）。
/// 層: 水面（60）より高い列は草・その下 3 層が土・それ未満は石。水面より低い列は、水面 60 まで水を詰め、水底の地表は砂（下は土 3 層、石）。
/// 鉄鉱石: 石の中だけに小さな塊を置く（y=5〜50、8 回試行、塊の大きさ 6）。
/// y=0 は必ず石（掘らない）。洞窟はまだ無いので、地表の列の中は空気にしない。
/// 乱数は System.Random を使わず、シードと座標からハッシュで作る。どのチャンクを先に生成しても同じ結果になる。
/// 鉄以外の鉱石（銅・金）は、spec に範囲が書かれていないため未実装（NOT IMPLEMENTED）。</summary>
public sealed class TerrainOneGenerator : IWorldGenerator
{
    /// <summary>平原の基準の高さと振幅（spec §4 plains: base_height 64, amplitude 8）。</summary>
    private const int BaseY = 64;
    private const int Amplitude = 8;

    /// <summary>値ノイズの格子間隔。spec に値が無いため、既存の NoiseTerrainGenerator の第 1 オクターブと同じ 32 を使う（未確認の値）。</summary>
    private const int Cell = 32;

    /// <summary>水面の高さ（spec §4 worldgen: sea_level 60）。水は y &lt; SeaLevel に置く。</summary>
    private const int SeaLevel = 60;

    /// <summary>地表の直下の土の層の厚さ（spec §4 plains: filler_depth 3）。</summary>
    private const int DirtDepth = 3;

    /// <summary>鉄鉱石（spec §4 ores/iron: min_y 5, max_y 50, attempts 8, size 6）。</summary>
    private const int IronMinY = 5;
    private const int IronMaxY = 50;
    private const int IronAttempts = 8;
    private const int IronSize = 6;

    /// <summary>塊の歩き方に使う 6 方向。</summary>
    private static readonly (int dx, int dy, int dz)[] Dirs =
    {
        (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1),
    };

    private readonly ushort _stone;
    private readonly ushort _dirt;
    private readonly ushort _grass;
    private readonly ushort _water;
    private readonly ushort _sand;
    private readonly ushort _ironOre;

    public TerrainOneGenerator(BlockRegistry registry)
    {
        _stone = Require(registry, "base:stone");
        _dirt = Require(registry, "base:dirt");
        _grass = Require(registry, "base:grass");
        _water = Require(registry, "base:water");
        _sand = Require(registry, "base:sand");
        _ironOre = Require(registry, "base:iron_ore");
    }

    // 本体 mod が読み込めていないと地形を作れないため、黙って 0 を使わずに明示的に失敗させる
    private static ushort Require(BlockRegistry registry, string name) =>
        registry.TryIdOf(name, out var id)
            ? id
            : throw new InvalidOperationException($"地形生成に必要なブロックが未登録です: {name}（本体 mod の読込に失敗している可能性があります）");

    public Chunk Generate(ChunkPos pos, long seed)
    {
        var chunk = new Chunk(pos);
        int baseWx = pos.CX * Chunk.SizeXZ;
        int baseWz = pos.CZ * Chunk.SizeXZ;

        var heights = new int[Chunk.SizeXZ, Chunk.SizeXZ];
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        {
            // ワールド座標で求めるため、チャンク境界をまたいで高さが連続する
            int h = SurfaceHeight(seed, baseWx + x, baseWz + z);
            heights[x, z] = h;

            int dirtFrom = Math.Max(0, h - DirtDepth);
            for (int y = 0; y < dirtFrom; y++) chunk.Set(x, y, z, _stone);
            for (int y = dirtFrom; y < h; y++) chunk.Set(x, y, z, _dirt);
            chunk.Set(x, h, z, h < SeaLevel ? _sand : _grass);
            for (int y = h + 1; y < SeaLevel; y++) chunk.Set(x, y, z, _water);
        }

        PlaceIron(chunk, pos, seed, heights);
        return chunk;
    }

    /// <summary>地表の高さ。丸めは Math.Floor（負の側でも一貫した向きに丸まる）。
    /// 値ノイズは [-1,1) なので、結果は 56〜71 に収まる（念のため clamp する）。</summary>
    private static int SurfaceHeight(long seed, int wx, int wz)
    {
        double n = NoiseTerrainGenerator.ValueNoise(seed, wx, wz, Cell, 1);
        int h = (int)Math.Floor(BaseY + Amplitude * n);
        return Math.Clamp(h, 1, Chunk.Height - 2);
    }

    /// <summary>鉄の塊を置く。塊の起点は周囲 3×3 チャンクから取り（塊の大きさは 5 ブロック以内に収まるので、これで足りる）、
    /// 起点と歩き方はシードと起点のチャンク・試行番号だけで決まる。この chunk に入る石のブロックだけを書き換える。</summary>
    private void PlaceIron(Chunk chunk, ChunkPos pos, long seed, int[,] heights)
    {
        int baseWx = pos.CX * Chunk.SizeXZ;
        int baseWz = pos.CZ * Chunk.SizeXZ;
        Span<(int x, int y, int z)> blob = stackalloc (int, int, int)[IronSize];

        for (int ocz = pos.CZ - 1; ocz <= pos.CZ + 1; ocz++)
        for (int ocx = pos.CX - 1; ocx <= pos.CX + 1; ocx++)
        for (int k = 0; k < IronAttempts; k++)
        {
            ulong h = Hash(seed, ocx, ocz, k, salt: 0x1F3A);
            int ox = ocx * Chunk.SizeXZ + (int)(h & 15);
            int oz = ocz * Chunk.SizeXZ + (int)((h >> 4) & 15);
            int oy = IronMinY + (int)((h >> 8) % (ulong)(IronMaxY - IronMinY + 1));

            // 起点から 5 歩以内の random walk で塊を作る
            blob[0] = (ox, oy, oz);
            int cx = ox, cy = oy, cz = oz;
            for (int i = 1; i < IronSize; i++)
            {
                ulong hs = Mix(h ^ ((ulong)i * 0xD1B54A32D192ED03UL));
                var d = Dirs[(int)(hs % (ulong)Dirs.Length)];
                cx += d.dx; cy += d.dy; cz += d.dz;
                blob[i] = (cx, cy, cz);
            }

            for (int i = 0; i < IronSize; i++)
            {
                var (wx, wy, wz) = blob[i];
                if (wy < IronMinY || wy > IronMaxY) continue;
                int lx = wx - baseWx, lz = wz - baseWz;
                if (lx < 0 || lx >= Chunk.SizeXZ || lz < 0 || lz >= Chunk.SizeXZ) continue;
                // 石の中だけ（土・砂・草・水・y=0 には入れない）
                int dirtFrom = Math.Max(0, heights[lx, lz] - DirtDepth);
                if (wy >= dirtFrom) continue;
                if (chunk.Get(lx, wy, lz) == _stone) chunk.Set(lx, wy, lz, _ironOre);
            }
        }
    }

    /// <summary>シード・チャンク座標・試行番号・種類ごとの 64 ビットのハッシュ。プロセスをまたいで不変。</summary>
    private static ulong Hash(long seed, int a, int b, int c, ulong salt)
    {
        unchecked
        {
            ulong h = Mix((ulong)seed + 0x9E3779B97F4A7C15UL * salt);
            h = Mix(h ^ ((ulong)(uint)a | ((ulong)(uint)b << 32)));
            h = Mix(h ^ (ulong)(uint)c);
            return h;
        }
    }

    private static ulong Mix(ulong z) => NoiseTerrainGenerator.Mix(z);
}
