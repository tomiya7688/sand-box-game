namespace SandBox.Core;

/// <summary>鉱石 1 種の定義（spec §4 ores）。石だけを置き換える。</summary>
public sealed record TerrainOre(ushort Block, int MinY, int MaxY, int Attempts, int Size);

/// <summary>洞窟の設定（design 2026-12-29 §2）。CarveList は掘ってよい掘る前のブロック ID（石・土・草を呼び出し側が渡す）。</summary>
public sealed record CaveSettings(IReadOnlyCollection<ushort> CarveList);

/// <summary>terrain-1 の生成に使うブロック ID と数値（spec §4・§5.5）。呼び出し側が渡す（後で mod の JSON から作る）。
/// ShoreBand: 地表が SeaLevel + ShoreBand 以下の列は、表面を砂にする。
/// Ores は順に置き、先の鉱石が石を取る。呼び出し側は順序を固定して渡す。
/// Caves が null のときは洞窟の処理を通らない（既定は無効）。</summary>
public sealed record TerrainOneSettings(
    ushort Stone, ushort Dirt, ushort Grass, ushort Water, ushort Sand,
    int BaseHeight, int Amplitude, int NoiseCell, int SeaLevel, int FillerDepth, int ShoreBand,
    IReadOnlyList<TerrainOre> Ores, CaveSettings? Caves = null);

/// <summary>terrain-1: 平原 1 種の地形（docs/superpowers/specs/2026-12-26-world-generation-design.md §4・§5）。
/// 地表: 2D 値ノイズ（基準の高さ ± 振幅）。
/// 層: 表面（草。水辺の帯より低ければ砂）・その下に土・それ未満は石。水面より低い列は、水面まで水を詰める。
/// 鉱石: 石の中だけに小さな塊を置く。
/// y=0 は必ず石（掘らない）。洞窟は Caves を指定したときだけ掘る。
/// 乱数は System.Random を使わず、シードと座標からハッシュで作る。どのチャンクを先に生成しても同じ結果になる。</summary>
public sealed class TerrainOneGenerator : IWorldGenerator
{
    /// <summary>塊は起点から Size-1 歩以内なので、これ以下なら周囲 3×3 チャンクの起点だけで足りる。</summary>
    private const int MaxOreSize = Chunk.SizeXZ;

    /// <summary>塊の歩き方に使う 6 方向。</summary>
    private static readonly (int dx, int dy, int dz)[] Dirs =
    {
        (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1),
    };

    private readonly TerrainOneSettings _s;

    public TerrainOneGenerator(TerrainOneSettings settings)
    {
        // ID 0 は空気。未設定のまま黙って穴だらけの地形を作らない
        if (settings.Stone == 0 || settings.Dirt == 0 || settings.Grass == 0 || settings.Water == 0 || settings.Sand == 0
            || settings.Ores.Any(o => o.Block == 0))
            throw new ArgumentException("地形生成のブロック ID が未設定（空気）です", nameof(settings));
        if (settings.NoiseCell < 1 || settings.Ores.Any(o => o.Size < 1 || o.Size > MaxOreSize || o.MinY > o.MaxY || o.Attempts < 0))
            throw new ArgumentException("地形生成の数値が範囲外です", nameof(settings));
        if (settings.Caves is { } caves && caves.CarveList.Contains((ushort)0))
            throw new ArgumentException("洞窟の掘ってよいブロック ID が空気です", nameof(settings));
        _s = settings;
    }

    public Chunk Generate(ChunkPos pos, long seed)
    {
        var chunk = new Chunk(pos);
        // 原点は checked で求める（範囲外のチャンクは OverflowException。黙って折り返さない）
        var origin = pos.ToWorldOrigin();
        int baseWx = origin.X;
        int baseWz = origin.Z;

        var heights = new int[Chunk.SizeXZ, Chunk.SizeXZ];
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        {
            // ワールド座標で求めるため、チャンク境界をまたいで高さが連続する
            int h = SurfaceHeight(seed, baseWx + x, baseWz + z);
            heights[x, z] = h;

            int dirtFrom = Math.Max(1, h - _s.FillerDepth);
            for (int y = 0; y < dirtFrom; y++) chunk.Set(x, y, z, _s.Stone);
            for (int y = dirtFrom; y < h; y++) chunk.Set(x, y, z, _s.Dirt);
            chunk.Set(x, h, z, h <= _s.SeaLevel + _s.ShoreBand ? _s.Sand : _s.Grass);
            for (int y = h + 1; y < _s.SeaLevel; y++) chunk.Set(x, y, z, _s.Water);
        }

        // 洞窟は水の後・鉱石の前（design §1）。鉱石は石だけを置き換えるので、空洞に浮かない
        if (_s.Caves is not null) CarveCaves(chunk, pos, seed, _s.Caves);

        for (int i = 0; i < _s.Ores.Count; i++) PlaceOre(chunk, pos, seed, heights, i);
        return chunk;
    }

    /// <summary>洞窟を掘る（design §1・§3・§4）。地表高さは外周 1 列を含む 18×18 で求め、3×3 の最小値を IsCarved に渡す。
    /// 入口はまだ無いので entranceColumn は false。掘るのは CarveList に入るブロックだけ。</summary>
    private void CarveCaves(Chunk chunk, ChunkPos pos, long seed, CaveSettings caves)
    {
        var carve = caves.CarveList.ToHashSet();
        int baseWx = pos.CX * Chunk.SizeXZ;
        int baseWz = pos.CZ * Chunk.SizeXZ;

        // ring[x + 1, z + 1] が局所 (x, z) の地表高さ（x, z は -1 から 16 まで）
        var ring = new int[Chunk.SizeXZ + 2, Chunk.SizeXZ + 2];
        // 掘る範囲（1 チャンクの x, z と y = MinY..高さの上端）の格子点を、このチャンクの間だけ覚える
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

            // 入口の列は天井が 3×3 の最小高さ、それ以外は −SurfaceMargin（spec 2026-12-28 §5）
            int wx = baseWx + x, wz = baseWz + z;
            bool entrance = CaveCarver.IsEntranceColumn(seed, wx, wz, min3, _s.SeaLevel);
            int top = entrance ? min3 : min3 - CaveCarver.SurfaceMargin;
            for (int y = CaveCarver.MinY; y <= top; y++)
            {
                if (!CaveCarver.IsCarved(density, wx, y, wz, min3, entrance)) continue;
                if (carve.Contains(chunk.Get(x, y, z))) chunk.Set(x, y, z, 0);
            }
        }
    }

    /// <summary>周囲 3×3 列の地表（草または砂）のどれかが掘られて空気になっているか（spec 2026-12-28 §8）。
    /// 掘るかどうかは Generate と同じ IsCarved と入口の判定で決める。洞窟なしのときは常に false。開始位置の探索に使う。</summary>
    public bool IsSurfaceDugAround(long seed, int wx, int wz)
    {
        if (_s.Caves is not { } caves) return false;
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            int cx = wx + dx, cz = wz + dz;
            int h = SurfaceHeight(seed, cx, cz);
            int min3 = int.MaxValue;
            for (int ez = -1; ez <= 1; ez++)
            for (int ex = -1; ex <= 1; ex++)
                min3 = Math.Min(min3, SurfaceHeight(seed, cx + ex, cz + ez));
            bool entrance = CaveCarver.IsEntranceColumn(seed, cx, cz, min3, _s.SeaLevel);
            if (!CaveCarver.IsCarved(seed, cx, h, cz, min3, entrance)) continue;
            // 地表の種類は Generate と同じ（水辺の帯は砂、それ以外は草）
            ushort surface = h <= _s.SeaLevel + _s.ShoreBand ? _s.Sand : _s.Grass;
            if (caves.CarveList.Contains(surface)) return true;
        }
        return false;
    }

    /// <summary>水面の高さ（設定どおり）。開始位置の探索に使う。</summary>
    public int SeaLevel => _s.SeaLevel;

    /// <summary>ワールド座標 (wx, wz) の地表の高さ（草または砂のブロックの y）。チャンクを作らずに求める。開始位置の探索に使う。</summary>
    public int SurfaceHeightAt(long seed, int wx, int wz) => SurfaceHeight(seed, wx, wz);

    /// <summary>地表の高さ。丸めは Math.Floor（負の側でも一貫した向きに丸まる）。
    /// チャンクの高さの外に出ないように clamp する。</summary>
    private int SurfaceHeight(long seed, int wx, int wz)
    {
        double n = NoiseTerrainGenerator.ValueNoise(seed, wx, wz, _s.NoiseCell, 1);
        int h = (int)Math.Floor(_s.BaseHeight + _s.Amplitude * n);
        return Math.Clamp(h, 1, Chunk.Height - 2);
    }

    /// <summary>鉱石の塊を置く。塊の起点は周囲 3×3 チャンクから取り、
    /// 起点と歩き方はシードと起点のチャンク・鉱石の番号・試行番号だけで決まる。この chunk に入る石のブロックだけを書き換える。</summary>
    private void PlaceOre(Chunk chunk, ChunkPos pos, long seed, int[,] heights, int oreIndex)
    {
        var ore = _s.Ores[oreIndex];
        long baseWx = (long)pos.CX * Chunk.SizeXZ;
        long baseWz = (long)pos.CZ * Chunk.SizeXZ;
        Span<(long x, int y, long z)> blob = stackalloc (long, int, long)[ore.Size];

        // 範囲は long で数える。int のままだと CX + 1 が int.MaxValue のときループ変数が折り返して終わらない。
        // int の外の隣は存在しないので飛ばす
        for (long lz0 = Math.Max(int.MinValue, pos.CZ - 1L); lz0 <= Math.Min(int.MaxValue, pos.CZ + 1L); lz0++)
        for (long lx0 = Math.Max(int.MinValue, pos.CX - 1L); lx0 <= Math.Min(int.MaxValue, pos.CX + 1L); lx0++)
        for (int k = 0; k < ore.Attempts; k++)
        {
            int ocx = (int)lx0, ocz = (int)lz0;
            ulong h = Hash(seed, ocx, ocz, k, salt: 0x1F3A + (ulong)oreIndex);
            // 座標は long で持つ。int のままだと、int の上限付近の起点（CX * 16 が 2^31 を超える）や
            // 塊の歩きが int を超えたとき、折り返して中心のチャンクの端（lx=15 付近）へ写り込む。
            // int の外の座標は下の lx / lz の範囲判定で落ちる
            long ox = (long)ocx * Chunk.SizeXZ + (int)(h & 15);
            long oz = (long)ocz * Chunk.SizeXZ + (int)((h >> 4) & 15);
            int oy = ore.MinY + (int)((h >> 8) % (ulong)(ore.MaxY - ore.MinY + 1));

            // 起点から Size-1 歩以内の random walk で塊を作る
            blob[0] = (ox, oy, oz);
            long cx = ox, cz = oz;
            int cy = oy;
            for (int i = 1; i < ore.Size; i++)
            {
                ulong hs = Mix(h ^ ((ulong)i * 0xD1B54A32D192ED03UL));
                var d = Dirs[(int)(hs % (ulong)Dirs.Length)];
                cx += d.dx; cy += d.dy; cz += d.dz;
                blob[i] = (cx, cy, cz);
            }

            for (int i = 0; i < ore.Size; i++)
            {
                var (wx, wy, wz) = blob[i];
                if (wy < Math.Max(1, ore.MinY) || wy > ore.MaxY) continue;
                // 差は long で求める。チャンクの外（int の外を含む）はここで落ちる
                long lx = wx - baseWx, lz = wz - baseWz;
                if (lx < 0 || lx >= Chunk.SizeXZ || lz < 0 || lz >= Chunk.SizeXZ) continue;
                int ilx = (int)lx, ilz = (int)lz;
                // 石の中だけ（土・砂・草・水・y=0 には入れない）
                int dirtFrom = Math.Max(1, heights[ilx, ilz] - _s.FillerDepth);
                if (wy >= dirtFrom) continue;
                if (chunk.Get(ilx, wy, ilz) == _s.Stone) chunk.Set(ilx, wy, ilz, ore.Block);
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
