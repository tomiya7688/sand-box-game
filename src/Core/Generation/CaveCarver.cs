namespace SandBox.Core;

/// <summary>洞窟の掘る判定の純関数（docs/superpowers/specs/2026-12-26-cave-generation-design.md §2・§3）。
/// 入力はシード・世界座標・地表高さ（3×3 の最小値）・入口フラグだけで、チャンクやブロックを読まない。
/// TerrainOneGenerator が呼ぶ（Caves 指定時だけ）。ゲーム側の指定は TerrainOneStart.cs が行う（terrain-2 のとき CaveSettings を渡す）。
/// 数値は仮（NOT VERIFIED）。系列は地形の乱数と分けるため、オクターブ番号を別にしてハッシュする。</summary>
public static class CaveCarver
{
    /// <summary>値を置く格子点の間隔（ブロック）。チャンク幅 16 は 4 の倍数なので、隣と同じ点を使う。</summary>
    internal const int SampleSpacing = 4;

    /// <summary>第 1 オクターブの格子間隔（水平 24、縦 12）。第 2 は半分。</summary>
    private const int CellXZ = 24;
    private const int CellY = 12;

    /// <summary>この値を超えるセルを空気にする。
    /// 設計書（docs/superpowers/specs/2026-12-26-cave-generation-design.md §5）は、掘れる範囲の 3〜15% が空洞になることを求める。
    /// 以前の 0.45 では体積の約 62% が洞窟になり、この検査に失敗した。0.45 に戻すと §5 の検査が壊れる。</summary>
    private const double Threshold = 0.675;

    /// <summary>掘る最低の高さ。y=0 もこれより下なので、常に掘らない。</summary>
    internal const int MinY = 5;

    /// <summary>入口でない列では、地表から何段を残すか（地表を含む 5 段）。</summary>
    internal const int SurfaceMargin = 5;

    /// <summary>
    /// 世界座標 (x, y, z) を掘るかどうか。掘る範囲は MinY ≤ y ≤ ceiling。
    /// ceiling は入口の列なら地表高さ、それ以外は地表高さ − SurfaceMargin。
    /// surfaceHeightMin3x3 は周囲 3×3 列の地表高さの最小値。
    /// 掘る前のブロックが一覧に入っているかは CanCarve で別に確かめる。
    /// </summary>
    public static bool IsCarved(long seed, long x, int y, long z, int surfaceHeightMin3x3, bool entranceColumn)
        => InRange(y, surfaceHeightMin3x3, entranceColumn)
           && (Density(seed, x, y, z) > Threshold || TunnelCarved(seed, x, y, z));

    /// <summary>IsCarved と同じ判定を、格子点の値を覚えておく入れ物（DensityCache）から行う。チャンクを作るときに使う。</summary>
    internal static bool IsCarved(DensityCache cache, long x, int y, long z, int surfaceHeightMin3x3, bool entranceColumn)
        => InRange(y, surfaceHeightMin3x3, entranceColumn)
           && (cache.Density(x, y, z) > Threshold || TunnelCarved(cache.Seed, x, y, z));

    /// <summary>トンネルの格子間隔（ブロック）。1 つの格子セルに折れ線（セグメント）を 1 本置く。
    /// 未実装（設計書 2026-12-30 cave-tunnels §3 との差）:
    /// 設計書の TunnelCellXZ = 96 は、まだ C# の定数になっていない。コードは TunnelCell = 32 を使う。
    /// 設計書の TunnelSearchCells = 2 は、まだ定数になっていない。コードは周囲 ±1 セルを探す。
    /// 半径 2・セル 32 なら ±1 で足りるので、結果は変わらない。
    /// これらの数値を mod の JSON の定数へ移す作業は #527 で行う。設計の全体は同じ設計書の §3。
    /// </summary>
    private const int TunnelCell = 32;

    /// <summary>トンネルの系列（格子端点の座標に 201〜206 を使う）。地形・洞窟・入口の系列（1, 2, 101）と分ける。
    /// 未実装（設計書 §3 との差）: 設計書の TunnelStartChance = 0.5、TunnelSegments = 6、
    /// TunnelSegLenMin/Max = 10/20 はまだ C# の定数になっていない（詳細は TunnelSegmentOf を参照）。
    /// 数値の移し替えは #527 で行う。設計の全体は同じ設計書の §3。
    /// </summary>
    private const int TunnelOctave = 201;

    /// <summary>トンネルの半径（セル）。設計書（2026-12-30 cave-tunnels §2）の 2 セル。
    /// 未実装（設計書 §3 との差）: 設計書の TunnelRadiusMin = 2 / TunnelRadiusMax = 3 は未実装。
    /// コードは半径を 2.0 に固定している（ランダムな半径は無い）。
    /// 設定へ移すのは #527 で行う。設計の全体は同じ設計書の §3。</summary>
    internal const double TunnelRadius = 2.0;

    /// <summary>格子セルごとのトンネルの折れ線（端点 A〜B）。端点はそのセルの中にある。</summary>
    internal readonly record struct TunnelSegment(double AX, double AY, double AZ, double BX, double BY, double BZ);

    /// <summary>
    /// 世界座標 (x, y, z) がトンネルの半径内にあるか（設計書 2026-12-30 cave-tunnels §2）。
    /// 入力はシードと座標だけで、近くの格子セルのセグメントから最短距離を求める。
    /// 掘る範囲（高さ・入口）は IsCarved が決めるので、ここでは見ない。
    /// </summary>
    public static bool TunnelCarved(long seed, long x, int y, long z)
    {
        var gx = FloorDiv(x, TunnelCell);
        var gy = FloorDiv(y, TunnelCell);
        var gz = FloorDiv(z, TunnelCell);
        var r2 = TunnelRadius * TunnelRadius;
        for (var dx = -1; dx <= 1; dx++)
        for (var dy = -1; dy <= 1; dy++)
        for (var dz = -1; dz <= 1; dz++)
        {
            // セグメントは自分の格子セルの箱の中にある。箱までの距離が半径を超えるなら、
            // ハッシュを作らずに飛ばす（結果は変わらない。地形生成の時間を抑えるため）。
            if (BoxDistanceSq(gx + dx, x, TunnelCell) + BoxDistanceSq(gy + dy, y, TunnelCell)
                + BoxDistanceSq(gz + dz, z, TunnelCell) > r2) continue;
            var segment = TunnelSegmentOf(seed, gx + dx, gy + dy, gz + dz);
            if (TunnelDistanceSq(segment, x, y, z) <= r2) return true;
        }

        return false;
    }

    /// <summary>格子セル (gx, gy, gz) のトンネルの折れ線を、シードと格子番号だけから作る。
    /// 簡略化（1 セル 1 本）: 設計書 §3 の次の値は未実装で、このメソッドは常に 1 本だけ返す。
    /// - TunnelStartChance = 0.5（セルにウォークを出す確率）: 未実装。どのセルにも必ず 1 本ある。
    /// - TunnelSegments = 6（ウォークの区間の最大数）と TunnelSegLenMin/Max = 10/20（区間の長さ）: 未実装。
    ///   ここでは端点を格子セルの中の 2 点として取るだけで、区間の数と長さは決めていない。
    /// - TunnelPitchMax = 0.35 rad（傾きの最大）と SlopeOpenMax = 2（斜面で開口を広げる段差の上限）: 未実装。
    /// これらは #527 で mod の JSON の定数として足す。設計の全体は docs/superpowers/specs/2026-12-30-cave-tunnels-design.md §3。
    /// </summary>
    internal static TunnelSegment TunnelSegmentOf(long seed, long gx, long gy, long gz)
    {
        double ox = (double)gx * TunnelCell;
        double oy = (double)gy * TunnelCell;
        double oz = (double)gz * TunnelCell;
        return new TunnelSegment(
            ox + Hash01(seed, TunnelOctave, gx, gy, gz) * TunnelCell,
            oy + Hash01(seed, TunnelOctave + 1, gx, gy, gz) * TunnelCell,
            oz + Hash01(seed, TunnelOctave + 2, gx, gy, gz) * TunnelCell,
            ox + Hash01(seed, TunnelOctave + 3, gx, gy, gz) * TunnelCell,
            oy + Hash01(seed, TunnelOctave + 4, gx, gy, gz) * TunnelCell,
            oz + Hash01(seed, TunnelOctave + 5, gx, gy, gz) * TunnelCell);
    }

    /// <summary>世界座標 (x, y, z) の近くにあり得るセグメント（周囲 3×3×3 の格子セル）を返す。
    /// セグメントは自分の格子セルの中にあるので、2 セル以内の点は必ずこの範囲に入る。</summary>
    internal static List<TunnelSegment> TunnelSegmentsNear(long seed, long x, int y, long z)
    {
        var gx = FloorDiv(x, TunnelCell);
        var gy = FloorDiv(y, TunnelCell);
        var gz = FloorDiv(z, TunnelCell);
        var list = new List<TunnelSegment>(27);
        for (var dx = -1; dx <= 1; dx++)
        for (var dy = -1; dy <= 1; dy++)
        for (var dz = -1; dz <= 1; dz++)
            list.Add(TunnelSegmentOf(seed, gx + dx, gy + dy, gz + dz));
        return list;
    }

    /// <summary>1 軸について、点 p から格子 g の区間 [g·size, g·size + size] までの距離の二乗。</summary>
    private static double BoxDistanceSq(long g, long p, int size)
    {
        double lo = (double)g * size;
        double hi = lo + size;
        var d = p < lo ? lo - p : p > hi ? p - hi : 0.0;
        return d * d;
    }

    /// <summary>点 (px, py, pz) から折れ線 s までの距離の二乗。</summary>
    internal static double TunnelDistanceSq(TunnelSegment s, double px, double py, double pz)
    {
        double dx = s.BX - s.AX, dy = s.BY - s.AY, dz = s.BZ - s.AZ;
        var len2 = dx * dx + dy * dy + dz * dz;
        var t = len2 > 0 ? ((px - s.AX) * dx + (py - s.AY) * dy + (pz - s.AZ) * dz) / len2 : 0.0;
        t = Math.Clamp(t, 0.0, 1.0);
        var qx = s.AX + t * dx - px;
        var qy = s.AY + t * dy - py;
        var qz = s.AZ + t * dz - pz;
        return qx * qx + qy * qy + qz * qz;
    }

    /// <summary>掘る高さの範囲（MinY ≤ y ≤ 天井）。</summary>
    private static bool InRange(int y, int surfaceHeightMin3x3, bool entranceColumn)
    {
        // y=0 は MinY 未満なので、ここで常に掘らない（§3）。
        if (y < MinY) return false;
        var ceiling = entranceColumn ? surfaceHeightMin3x3 : surfaceHeightMin3x3 - SurfaceMargin;
        return y <= ceiling;
    }

    /// <summary>入口の格子間隔・系列・閾値（spec 2026-12-28 §6）。系列は地形と洞窟の系列（1, 2）と分ける。</summary>
    private const int EntranceCell = 48;
    private const int EntranceOctave = 101;
    private const double EntranceThreshold = 0.6;

    /// <summary>入口の列か（spec 2026-12-28 §5 の 2）。surfaceHeightMin3x3 は 3×3 の地表高さの最小値 m。
    /// m が水面 + 2 以下の列は入口にしない（水に接しないため）。入口の列の天井は m（IsCarved が決める）。</summary>
    public static bool IsEntranceColumn(long seed, long x, long z, int surfaceHeightMin3x3, int seaLevel)
    {
        if (surfaceHeightMin3x3 <= seaLevel + 2) return false;
        var n = (NoiseTerrainGenerator.ValueNoise(seed, x, z, EntranceCell, EntranceOctave) + 1) / 2;
        return n > EntranceThreshold;
    }

    /// <summary>掘る前のブロックの種類が、掘ってよい一覧（§3 の carve）に入っているか。</summary>
    internal static bool CanCarve(string preCarveKind, IReadOnlyCollection<string> carveList)
        => carveList.Contains(preCarveKind);

    /// <summary>格子点（4 ブロックごと）の値を、世界座標の位置で三線形補間した密度（0〜1 付近）。</summary>
    internal static double Density(long seed, long x, int y, long z)
    {
        // 格子点の座標は long で作る（int.MaxValue 付近で x0 + 4 が折り返さないように）。
        long x0 = FloorDiv(x, SampleSpacing) * SampleSpacing;
        long y0 = FloorDiv(y, SampleSpacing) * SampleSpacing;
        long z0 = FloorDiv(z, SampleSpacing) * SampleSpacing;
        var tx = (double)(x - x0) / SampleSpacing;
        var ty = (double)(y - y0) / SampleSpacing;
        var tz = (double)(z - z0) / SampleSpacing;

        double sum = 0;
        for (var dx = 0; dx <= 1; dx++)
        for (var dy = 0; dy <= 1; dy++)
        for (var dz = 0; dz <= 1; dz++)
        {
            var w = (dx == 1 ? tx : 1 - tx) * (dy == 1 ? ty : 1 - ty) * (dz == 1 ? tz : 1 - tz);
            sum += w * Sample(seed, x0 + dx * SampleSpacing, y0 + dy * SampleSpacing, z0 + dz * SampleSpacing);
        }

        return sum;
    }

    /// <summary>格子点の値。2 オクターブを 1 : 1/2 で重ね、0〜1 に正規化する。</summary>
    internal static double Sample(long seed, double px, double py, double pz)
    {
        var o1 = Octave(seed, 1, px, py, pz, CellXZ, CellY);
        var o2 = Octave(seed, 2, px, py, pz, CellXZ / 2, CellY / 2);
        return (o1 + 0.5 * o2) / 1.5;
    }

    /// <summary>1 オクターブの値ノイズ。格子の節の値をハッシュで出し、三線形補間する。</summary>
    private static double Octave(long seed, int octave, double wx, double wy, double wz, int cellXZ, int cellY)
    {
        var ux = wx / cellXZ;
        var uy = wy / cellY;
        var uz = wz / cellXZ;
        var ix = (int)Math.Floor(ux);
        var iy = (int)Math.Floor(uy);
        var iz = (int)Math.Floor(uz);
        var fx = ux - ix;
        var fy = uy - iy;
        var fz = uz - iz;

        double result = 0;
        for (var dx = 0; dx <= 1; dx++)
        for (var dy = 0; dy <= 1; dy++)
        for (var dz = 0; dz <= 1; dz++)
        {
            var w = (dx == 1 ? fx : 1 - fx) * (dy == 1 ? fy : 1 - fy) * (dz == 1 ? fz : 1 - fz);
            result += w * Hash01(seed, octave, ix + dx, iy + dy, iz + dz);
        }

        return result;
    }

    /// <summary>シードと系列と格子の節から、0 以上 1 未満の値を出す。共有の乱数は使わない。</summary>
    private static double Hash01(long seed, int octave, long i, long j, long k)
    {
        unchecked
        {
            var h = Mix(0x9E3779B97F4A7C15UL ^ (uint)seed);
            // int に収まるシードは従来と同じ値にする。収まらないシードは上位 32 ビットも混ぜる。
            if (seed != (int)seed) h = Mix(h ^ (uint)(seed >> 32));
            h = Mix(h ^ (uint)octave);
            h = Mix(h ^ (uint)i);
            h = Mix(h ^ (uint)j);
            h = Mix(h ^ (uint)k);
            return (h >> 11) * (1.0 / (1UL << 53));
        }
    }

    private static ulong Mix(ulong z)
    {
        unchecked
        {
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    /// <summary>負の数も切り下げる整数の割り算（b は正）。</summary>
    internal static long FloorDiv(long a, int b)
        => a >= 0 ? a / b : -((-a - 1) / b) - 1;
    /// <summary>1 回の掘る作業（チャンク 1 つ分）の格子点の値を覚える。Density と同じ値を返す（テストで確かめる）。
    /// 範囲の外は使わない（呼び出し側が掘る範囲の座標だけを渡す）。値は必要になったときに 1 つずつ作る。</summary>
    internal sealed class DensityCache
    {
        private readonly long _seed;
        private readonly long _x0, _y0, _z0;
        private readonly int _ny, _nz;
        private readonly double[] _values;

        /// <summary>座標の範囲（両端を含む）を覆う格子点の入れ物を作る。</summary>
        public DensityCache(long seed, long minX, long maxX, int minY, int maxY, long minZ, long maxZ)
        {
            _seed = seed;
            _x0 = FloorDiv(minX, SampleSpacing) * SampleSpacing;
            _y0 = FloorDiv(minY, SampleSpacing) * SampleSpacing;
            _z0 = FloorDiv(minZ, SampleSpacing) * SampleSpacing;
            // 上端は 1 格子点ぶん余分に取る（三線形補間が上の隣の点を使うため）
            int nx = (int)((FloorDiv(maxX, SampleSpacing) * SampleSpacing - _x0) / SampleSpacing + 2);
            _ny = (int)((FloorDiv(maxY, SampleSpacing) * SampleSpacing - _y0) / SampleSpacing + 2);
            _nz = (int)((FloorDiv(maxZ, SampleSpacing) * SampleSpacing - _z0) / SampleSpacing + 2);
            _values = new double[nx * _ny * _nz];
            Array.Fill(_values, double.NaN);
        }

        /// <summary>この入れ物のシード（トンネルの判定に使う）。</summary>
        public long Seed => _seed;

        /// <summary>CaveCarver.Density と同じ三線形補間。格子点の値は初回だけ Sample で作る。</summary>
        public double Density(long x, int y, long z)
        {
            long x0 = FloorDiv(x, SampleSpacing) * SampleSpacing;
            long y0 = FloorDiv(y, SampleSpacing) * SampleSpacing;
            long z0 = FloorDiv(z, SampleSpacing) * SampleSpacing;
            var tx = (double)(x - x0) / SampleSpacing;
            var ty = (double)(y - y0) / SampleSpacing;
            var tz = (double)(z - z0) / SampleSpacing;

            double sum = 0;
            for (var dx = 0; dx <= 1; dx++)
            for (var dy = 0; dy <= 1; dy++)
            for (var dz = 0; dz <= 1; dz++)
            {
                var w = (dx == 1 ? tx : 1 - tx) * (dy == 1 ? ty : 1 - ty) * (dz == 1 ? tz : 1 - tz);
                sum += w * Node(x0 + dx * SampleSpacing, y0 + dy * SampleSpacing, z0 + dz * SampleSpacing);
            }
            return sum;
        }

        private double Node(long px, long py, long pz)
        {
            long li = ((px - _x0) / SampleSpacing * _ny + (py - _y0) / SampleSpacing) * _nz + (pz - _z0) / SampleSpacing;
            int i = (int)li;
            var v = _values[i];
            if (double.IsNaN(v)) _values[i] = v = Sample(_seed, px, py, pz);
            return v;
        }
    }
}
