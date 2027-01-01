namespace SandBox.Core;

/// <summary>
/// 水の波の定数（3 つの正弦波）。出典は仕様書 docs/superpowers/specs/2026-12-13-visual-design.md 第 4.d 節「水」。
/// Core がこの値の唯一の出所で、シェーダは uniform としてここから受け取る。
/// </summary>
public sealed class WaterParams
{
    /// <summary>既定の波の定数。</summary>
    public static readonly WaterParams Default = new(
        // #48: 旧値（0.040, 0.025, 0.012）は波が見えにくかったため 1.5 倍。水面の上端 0.875 + 0.1155 < 1.0 に収まる
        amplitudes: new double[] { 0.060, 0.0375, 0.018 },
        directions: new (double X, double Z)[] { (1.0, 0.3), (-0.6, 1.0), (0.2, -1.0) },
        wavelengths: new double[] { 6.0, 3.1, 1.7 },
        speeds: new double[] { 0.8, 1.1, 1.5 },
        phases: new double[] { 0.0, 1.7, 4.1 });

    /// <summary>
    /// 波の定数を作る。4 つの配列はすべて長さ 3 でなければならない。
    /// </summary>
    public WaterParams(
        IReadOnlyList<double> amplitudes,
        IReadOnlyList<(double X, double Z)> directions,
        IReadOnlyList<double> wavelengths,
        IReadOnlyList<double> speeds,
        IReadOnlyList<double> phases)
    {
        if (amplitudes.Count != 3 || directions.Count != 3 || wavelengths.Count != 3 || speeds.Count != 3 || phases.Count != 3)
        {
            throw new ArgumentException("水の波は 3 本そろえる必要がある（各配列の長さは 3）。");
        }

        // 呼び出し側が後から配列を書き換えても定数が変わらないよう、コピーして持つ。
        Amplitudes = amplitudes.ToArray();
        Directions = directions.ToArray();
        Wavelengths = wavelengths.ToArray();
        Speeds = speeds.ToArray();
        Phases = phases.ToArray();
    }

    /// <summary>各波の振幅。</summary>
    public IReadOnlyList<double> Amplitudes { get; }

    /// <summary>各波の進行方向（正規化せずに持つ。計算のときに正規化する）。</summary>
    public IReadOnlyList<(double X, double Z)> Directions { get; }

    /// <summary>各波の波長。</summary>
    public IReadOnlyList<double> Wavelengths { get; }

    /// <summary>各波の速さ。</summary>
    public IReadOnlyList<double> Speeds { get; }

    /// <summary>各波の初期位相。</summary>
    public IReadOnlyList<double> Phases { get; }

    /// <summary>波の高さの上限（振幅の和）。既定では 0.1155。</summary>
    public double MaxHeight => Amplitudes[0] + Amplitudes[1] + Amplitudes[2];
}
