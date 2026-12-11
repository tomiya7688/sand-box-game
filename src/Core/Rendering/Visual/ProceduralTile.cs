namespace SandBox.Core;

/// <summary>
/// ブロックの手続き模様（16x16 の明暗マップ）。出典は docs/superpowers/plans の visual phase 3 計画（Task 1）。
/// 各画素の乗数 m を作り、byte = round(m / Gain × 255) で格納する。byte 255 は乗数 <see cref="Gain"/> に当たる。
/// 出力は行優先（index = y × 16 + x）。ハッシュは seed と座標から決まり、同じ入力で同じ模様になる。
/// </summary>
public static class ProceduralTile
{
    /// <summary>一辺の画素数。</summary>
    public const int Size = 16;

    /// <summary>byte 255 に対応する乗数。</summary>
    public const double Gain = 1.10;

    /// <summary>外周 1 画素に掛ける係数。</summary>
    public const double EdgeFactor = 0.90;

    /// <summary>模様の名前。順番 = atlas のセル番号。</summary>
    public static readonly string[] Patterns = { "speckle", "grain", "blocks", "leafy", "flat" };

    /// <summary>
    /// 座標と seed からの 32 bit ハッシュ（unchecked の uint 演算）。
    /// </summary>
    public static uint Hash(int seed, int x, int y)
    {
        unchecked
        {
            uint h = (uint)seed * 0x9E3779B1u ^ (uint)x * 0x85EBCA6Bu ^ (uint)y * 0xC2B2AE35u;
            h ^= h >> 16;
            h *= 0x85EBCA6Bu;
            h ^= h >> 13;
            h *= 0xC2B2AE35u;
            h ^= h >> 16;
            return h;
        }
    }

    /// <summary>模様を生成する。長さ Size × Size の byte 配列（行優先）。未知のパターンは ArgumentException。</summary>
    public static byte[] Generate(string pattern, int seed)
    {
        var result = new byte[Size * Size];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                double m = Multiplier(pattern, seed, x, y);
                bool isEdge = x == 0 || x == Size - 1 || y == 0 || y == Size - 1;
                if (isEdge) m *= EdgeFactor;
                m = Math.Clamp(m, 0.0, Gain);
                result[y * Size + x] = (byte)Math.Round(m / Gain * 255, MidpointRounding.AwayFromZero);
            }
        }
        return result;
    }

    /// <summary>byte を乗数に戻す。b / 255 × Gain。</summary>
    public static double Decode(byte b) => b / 255.0 * Gain;

    /// <summary>外周補正前の乗数 m。パターンごとの式。</summary>
    private static double Multiplier(string pattern, int seed, int x, int y)
    {
        switch (pattern)
        {
            case "speckle":
                return 1 + 0.06 * Signed(Hash(seed, x, y));
            case "grain":
                return 1 + 0.08 * Signed(Hash(seed, -1, y)) + 0.03 * Signed(Hash(seed, x, y));
            case "blocks":
                {
                    bool grout = y % 4 == 3 || x % 8 == ((y / 4) % 2 == 0 ? 0 : 4);
                    return (grout ? 0.82 : 1.0) * (1 + 0.06 * Signed(Hash(seed, x, y)));
                }
            case "leafy":
                return 1 + 0.10 * Signed(Hash(seed, x / 2, y / 2));
            case "flat":
                return 1.0;
            default:
                throw new ArgumentException($"未知の模様パターンです: {pattern}", nameof(pattern));
        }
    }

    /// <summary>ハッシュを −1..1 に写す。</summary>
    private static double Signed(uint h) => h / 4294967295.0 * 2 - 1;
}
