using System.Globalization;
using System.Text;

namespace SandBox.Core;

/// <summary>生成定義（バイオーム・worldgen・鉱石）の指紋（設計 §5.2・§6）。名前だけで作るので、ブロック ID の割り当てに依らない。
/// 保存済みの指紋と違えば警告する（保存値は書き換えない）。</summary>
public static class GeneratorFingerprint
{
    /// <summary>定義から 16 桁の 16 進の指紋を作る（FNV-1a 64 bit。プロセスをまたいで不変）。鉱石の順は ID の序数順に直す。
    /// caveCarveNames は洞窟を有効にしたときだけ渡す（掘ってよいブロックの名前）。null（洞窟なし）のときは洞窟の行を入れないので、洞窟なしの指紋は変わらない。
    /// 名前の順は序数順に直す。</summary>
    public static string Compute(BiomeDefinition biome, WorldGenDefinition worldGen, IEnumerable<OreDefinition> ores,
        IEnumerable<string>? caveCarveNames = null)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.Append("terrain-1");
        sb.Append(inv, $"|biome={biome.Id},{biome.BaseHeight},{biome.Amplitude},{biome.Top},{biome.Filler},{biome.FillerDepth}");
        sb.Append(inv, $"|worldgen={worldGen.Id},{worldGen.Stone},{worldGen.Water},{worldGen.WaterBed},{worldGen.SeaLevel},{worldGen.NoiseCell},{worldGen.ShoreBand}");
        foreach (var o in ores.OrderBy(o => o.Id, StringComparer.Ordinal))
            sb.Append(inv, $"|ore={o.Id},{o.Block},{o.MinY},{o.MaxY},{o.Attempts},{o.Size}");
        if (caveCarveNames is not null)
        {
            var names = caveCarveNames.ToList();
            foreach (var n in names)
            {
                if (n is null) throw new ArgumentException("洞窟の名前に null は使えません。", nameof(caveCarveNames));
                if (n.Contains(',')) throw new ArgumentException($"洞窟の名前にカンマは使えません: {n}", nameof(caveCarveNames));
            }
            sb.Append(inv, $"|caves={string.Join(",", names.OrderBy(n => n, StringComparer.Ordinal))}");
        }

        ulong h = 0xCBF29CE484222325UL;
        foreach (var b in Encoding.UTF8.GetBytes(sb.ToString()))
        {
            h ^= b;
            h *= 0x100000001B3UL;
        }
        return h.ToString("x16", inv);
    }

    /// <summary>保存済みの指紋と今の指紋を比べる。保存値が無い（null）なら一致扱いで null を返す（呼び出し側が今の値を書く）。
    /// 違えば警告の文を返す。</summary>
    public static string? Mismatch(string? stored, string current)
    {
        if (stored is null || stored == current) return null;
        return $"生成定義の指紋が保存時と違います（保存: {stored}、今: {current}）。地形が保存済みの地形と食い違うことがあります。保存値は書き換えません。";
    }
}
