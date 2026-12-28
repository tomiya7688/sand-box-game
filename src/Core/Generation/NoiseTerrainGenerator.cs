namespace SandBox.Core;

/// <summary>値ノイズ（格子点の値を smoothstep で補間）を 2 オクターブ重ねた高さで地形を作る生成器。
/// 乱数は共有の System.Random を使わず、シードと格子座標からハッシュで値を出すため、同じシードと座標からは必ず同じ結果になる。
/// 層: 地表 h が草、その下 3 層（h-3〜h-1）が土、それ未満は石、h より上は空気（0）。
/// 洞窟（#316）: 石の中を CaveCarver で掘る（地表の直下 5 段は残す）。</summary>
public sealed class NoiseTerrainGenerator : IWorldGenerator
{
    /// <summary>基準の高さ。256 段の中央付近に置き、地下の石層と上の空間を両方確保する。</summary>
    private const int BaseY = 64;

    /// <summary>第 1 オクターブ: 格子間隔（ブロック数）と振幅（ブロック数）。丘を 1〜2 チャンク単位で見せる。</summary>
    private const int Cell1 = 32;
    private const int Amp1 = 12;

    /// <summary>第 2 オクターブ: 細部を足す。第 1 の半分の間隔・1/3 の振幅。</summary>
    private const int Cell2 = 16;
    private const int Amp2 = 4;

    /// <summary>地表の草の直下の土の層の厚さ（h-3〜h-1）。</summary>
    private const int DirtDepth = 3;

    private readonly ushort _stone;
    private readonly ushort _dirt;
    private readonly ushort _grass;

    public NoiseTerrainGenerator(BlockRegistry registry)
    {
        _stone = Require(registry, "base:stone");
        _dirt = Require(registry, "base:dirt");
        _grass = Require(registry, "base:grass");
    }

    // 本体 mod が読み込めていないと地形を作れないため、黙って 0 を使わずに明示的に失敗させる
    private static ushort Require(BlockRegistry registry, string name) =>
        registry.TryIdOf(name, out var id)
            ? id
            : throw new InvalidOperationException($"地形生成に必要なブロックが未登録です: {name}（本体 mod の読込に失敗している可能性があります）");

    public Chunk Generate(ChunkPos pos, long seed)
    {
        var chunk = new Chunk(pos);
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        {
            // ワールド座標で求めるため、チャンク境界をまたいで高さが連続する
            int wx = pos.CX * Chunk.SizeXZ + x;
            int wz = pos.CZ * Chunk.SizeXZ + z;
            int h = SurfaceHeight(seed, wx, wz);

            int dirtFrom = Math.Max(0, h - DirtDepth);
            for (int y = 0; y < dirtFrom; y++) chunk.Set(x, y, z, _stone);
            for (int y = dirtFrom; y < h; y++) chunk.Set(x, y, z, _dirt);
            chunk.Set(x, h, z, _grass);
        }
        CarveCaves(chunk, pos, seed);
        return chunk;
    }

    /// <summary>洞窟を掘る（#316）。掘るのは CaveCarver の帯だけ（y ≥ MinY、3×3 の地表の最小値 − SurfaceMargin 以下）。
    /// その範囲は石だけなので、掘る一覧の確認は要らない。地表の直下の段は固体のまま残る。</summary>
    private static void CarveCaves(Chunk chunk, ChunkPos pos, long seed)
    {
        int baseWx = pos.CX * Chunk.SizeXZ;
        int baseWz = pos.CZ * Chunk.SizeXZ;
        var density = new CaveCarver.DensityCache(seed, baseWx, baseWx + Chunk.SizeXZ - 1, CaveCarver.MinY, Chunk.Height - 1,
            baseWz, baseWz + Chunk.SizeXZ - 1);
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        {
            int wx = baseWx + x, wz = baseWz + z;
            int min3 = int.MaxValue;
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
                min3 = Math.Min(min3, SurfaceHeight(seed, wx + dx, wz + dz));

            int top = min3 - CaveCarver.SurfaceMargin;
            for (int y = CaveCarver.MinY; y <= top; y++)
                if (CaveCarver.IsCarved(density, wx, y, wz, min3, entranceColumn: false)) chunk.Set(x, y, z, 0);
        }
    }

    /// <summary>地表の高さ。丸めは Math.Floor（負の側でも一貫した向きに丸まる）。
    /// 値ノイズは [-1,1] なので h は 48〜79 に収まるが、念のため [1, Height-2] に clamp する。</summary>
    private static int SurfaceHeight(long seed, int wx, int wz)
    {
        double n1 = ValueNoise(seed, wx, wz, Cell1, 1);
        double n2 = ValueNoise(seed, wx, wz, Cell2, 2);
        double hf = BaseY + Amp1 * n1 + Amp2 * n2;
        int h = (int)Math.Floor(hf);
        return Math.Clamp(h, 1, Chunk.Height - 2);
    }

    /// <summary>格子間隔 cell の値ノイズ。戻り値は [-1,1]。octave は格子点ハッシュの系列を分けるための番号。</summary>
    internal static double ValueNoise(long seed, int x, int z, int cell, int octave)
    {
        int gx = (int)Math.Floor((double)x / cell);
        int gz = (int)Math.Floor((double)z / cell);
        int fx = x - gx * cell;
        int fz = z - gz * cell;
        double tx = Smooth((double)fx / cell);
        double tz = Smooth((double)fz / cell);

        double v00 = Lattice(seed, gx, gz, octave);
        double v10 = Lattice(seed, gx + 1, gz, octave);
        double v01 = Lattice(seed, gx, gz + 1, octave);
        double v11 = Lattice(seed, gx + 1, gz + 1, octave);

        double a = v00 + (v10 - v00) * tx;
        double b = v01 + (v11 - v01) * tx;
        return a + (b - a) * tz;
    }

    /// <summary>smoothstep: 3t² − 2t³。格子の境界で傾きが 0 になり、継ぎ目が目立たない。</summary>
    private static double Smooth(double t) => t * t * (3 - 2 * t);

    /// <summary>格子点の値 [-1,1]。シード・格子座標・オクターブから SplitMix64 風の混合で作る（プロセスをまたいで不変）。</summary>
    private static double Lattice(long seed, int gx, int gz, int octave)
    {
        unchecked
        {
            ulong key = (ulong)(uint)gx | ((ulong)(uint)gz << 32);
            ulong h = Mix((ulong)seed + 0x9E3779B97F4A7C15UL * (ulong)(octave + 1));
            h = Mix(h ^ key);
            // 上位 53 ビットを [0,1) に正規化し、[-1,1) に写す
            double u = (h >> 11) * (1.0 / (1UL << 53));
            return u * 2.0 - 1.0;
        }
    }

    internal static ulong Mix(ulong z)
    {
        unchecked
        {
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}
