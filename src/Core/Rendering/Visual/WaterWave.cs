namespace SandBox.Core;

/// <summary>
/// 水面の傾き（∂h/∂x、∂h/∂z）。
/// </summary>
public readonly record struct WaveSlope(double Hx, double Hz);

/// <summary>
/// 水面の波の式。h(x, z, t) = Σ A_i sin(k_i·(x, z) + ω_i t + φ_i)。
/// 出典は仕様書第 4.d 節「水」。描画側（シェーダ）は同じ式を water_wave.gdshaderinc に 1 回だけ書く。
/// </summary>
public static class WaterWave
{
    /// <summary>水面の高さ h(x, z, t)。</summary>
    public static double Height(double x, double z, double t, WaterParams p)
    {
        double sum = 0;
        for (int i = 0; i < 3; i++)
        {
            var (kx, kz, omega) = Wave(i, p);
            sum += p.Amplitudes[i] * Math.Sin(kx * x + kz * z + omega * t + p.Phases[i]);
        }

        return sum;
    }

    /// <summary>水面の傾き（解析式）。法線は (−hx, 1, −hz)。</summary>
    public static WaveSlope Slope(double x, double z, double t, WaterParams p)
    {
        double hx = 0;
        double hz = 0;
        for (int i = 0; i < 3; i++)
        {
            var (kx, kz, omega) = Wave(i, p);
            double c = p.Amplitudes[i] * Math.Cos(kx * x + kz * z + omega * t + p.Phases[i]);
            hx += c * kx;
            hz += c * kz;
        }

        return new WaveSlope(hx, hz);
    }

    /// <summary>i 番目の波の波数ベクトル (k_x, k_z) と角速度 ω。方向は正規化して使う。</summary>
    private static (double Kx, double Kz, double Omega) Wave(int i, WaterParams p)
    {
        var (dx, dz) = p.Directions[i];
        double length = Math.Sqrt(dx * dx + dz * dz);
        double wavenumber = 2 * Math.PI / p.Wavelengths[i];
        double kx = dx / length * wavenumber;
        double kz = dz / length * wavenumber;
        double omega = wavenumber * p.Speeds[i];
        return (kx, kz, omega);
    }
}
