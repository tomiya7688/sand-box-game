namespace SandBox.Core;

/// <summary>値ノイズ（格子点の値を smoothstep で補間）を 2 オクターブ重ねた高さで地形を作る生成器。
/// 乱数は共有の System.Random を使わず、シードと格子座標からハッシュで値を出すため、同じシードと座標からは必ず同じ結果になる。
/// 層: 地表 h が草、その下 3 層（h-3〜h-1）が土、それ未満は石、h より上は空気（0）。</summary>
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

    /// <summary>石・土・草のブロック名（worldgen の surface 節の値）。</summary>
    public string StoneName { get; }
    public string DirtName { get; }
    public string GrassName { get; }

    /// <summary>名前は呼び出し側が worldgen の surface 節から渡す（C# はブロック ID を決めない。Issue #529）。
    /// 名前が空なら ArgumentException、登録されていなければ InvalidOperationException。</summary>
    public NoiseTerrainGenerator(BlockRegistry registry, string stoneName, string dirtName, string grassName)
    {
        StoneName = stoneName;
        DirtName = dirtName;
        GrassName = grassName;
        _stone = Require(registry, stoneName, nameof(stoneName), "石");
        _dirt = Require(registry, dirtName, nameof(dirtName), "土");
        _grass = Require(registry, grassName, nameof(grassName), "草");
    }

    // 本体 mod が読み込めていないと地形を作れないため、黙って 0 を使わずに明示的に失敗させる
    private static ushort Require(BlockRegistry registry, string name, string paramName, string role)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException($"地形生成の地表ブロック（{role}）の名前がありません。worldgen の surface 節を確認してください", paramName);
        return registry.TryIdOf(name, out var id)
            ? id
            : throw new InvalidOperationException($"地形生成に必要なブロックが未登録です: {name}（{role}。本体 mod の読込に失敗している可能性があります）");
    }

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

        // 洞窟は石・土・草の層を作った後に掘る（TerrainOneGenerator と同じ順序）
        CarveCaves(chunk, pos, seed);
        return chunk;
    }

    /// <summary>洞窟を掘る（TerrainOneGenerator.CarveCaves と同じ判定）。地表高さは外周 1 列を含む 18×18 で求め、
    /// 3×3 の最小値を CaveCarver.IsCarved に渡す。入口はまだ無いので entranceColumn は false（地表は掘らない）。
    /// 掘るのは石・土・草のブロックだけ。y=0 は CaveCarver.MinY 未満なので掘らない。</summary>
    private void CarveCaves(Chunk chunk, ChunkPos pos, long seed)
    {
        int baseWx = pos.CX * Chunk.SizeXZ;
        int baseWz = pos.CZ * Chunk.SizeXZ;

        // ring[x + 1, z + 1] が局所 (x, z) の地表高さ（x, z は -1 から 16 まで）
        var ring = new int[Chunk.SizeXZ + 2, Chunk.SizeXZ + 2];
        var density = new CaveCarver.DensityCache(seed, baseWx, baseWx + Chunk.SizeXZ - 1, CaveCarver.MinY, Chunk.Height - 1,
            baseWz, baseWz + Chunk.SizeXZ - 1);
        for (int z = -1; z <= Chunk.SizeXZ; z++)
        for (int x = -1; x <= Chunk.SizeXZ; x++)
            ring[x + 1, z + 1] = SurfaceHeight(seed, baseWx + x, baseWz + z);

        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        {
            int min3 = int.MaxValue;
            for (int dz = 0; dz <= 2; dz++)
            for (int dx = 0; dx <= 2; dx++)
                min3 = Math.Min(min3, ring[x + dx, z + dz]);

            // 入口なしの列: 天井は 3×3 の最小高さ − SurfaceMargin（地表を残す）
            int wx = baseWx + x, wz = baseWz + z;
            int top = min3 - CaveCarver.SurfaceMargin;
            for (int y = CaveCarver.MinY; y <= top; y++)
            {
                if (!CaveCarver.IsCarved(density, wx, y, wz, min3, entranceColumn: false)) continue;
                ushort id = chunk.Get(x, y, z);
                if (id == _stone || id == _dirt || id == _grass) chunk.Set(x, y, z, 0);
            }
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
