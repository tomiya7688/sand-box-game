using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>
/// 波の式の比較（R4）。water_parity.gdshader が Core と同じ式で高さを描き、その画素を読み戻して
/// Core の WaterWave.Height と比べる。`-- --water-parity --out &lt;dir&gt;` のときだけ Main から走る。
/// 結果は &lt;dir&gt;/water-parity.json に書き、一致なら終了コード 0、不一致なら 1 で終わる。
/// </summary>
public partial class WaterParityCheck : Node
{
    /// <summary>起動引数のフラグ。</summary>
    public const string Flag = "--water-parity";

    /// <summary>比較する時刻。</summary>
    private static readonly double[] Times = { 0.0, 1.3, 7.9 };

    /// <summary>比較する画素数（16x1 の 1 行）。</summary>
    private const int Width = 16;

    /// <summary>一致とみなす絶対差（高さの単位）。</summary>
    private const double Tolerance = 5e-4;

    private const int ExitPass = 0;
    private const int ExitMismatch = 1;
    private const int ExitError = 3;

    /// <summary>引数に --water-parity があるか。</summary>
    public static bool IsRequested(string[] args) => Array.IndexOf(args, Flag) >= 0;

    public override void _Ready()
    {
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        string outDir;
        try
        {
            outDir = OutDirFrom(OS.GetCmdlineUserArgs());
        }
        catch (ArgumentException e)
        {
            GD.PushError(e.Message);
            GetTree().Quit(ExitError);
            return;
        }

        try
        {
            var limit = WaterParams.Default.MaxHeight;

            var viewport = new SubViewport
            {
                Size = new Vector2I(Width, 1),
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                Disable3D = true,
            };
            AddChild(viewport);

            var material = new ShaderMaterial
            {
                Shader = ResourceLoader.Load<Shader>("res://src/Godot/Visual/Shaders/water_parity.gdshader"),
            };
            WaterMaterialFactory.ApplyWaveUniforms(material);
            material.SetShaderParameter("height_limit", (float)limit);
            viewport.AddChild(new ColorRect { Size = new Vector2(Width, 1), Material = material });

            var results = new List<object>();
            var allPassed = true;
            double overallMax = 0;
            foreach (var t in Times)
            {
                // Godot 側の uniform は float。Core へも同じ float の値を渡して、丸めの差を比べない
                var tf = (float)t;
                material.SetShaderParameter("check_time", tf);
                // 時刻を変えたあと 2 回の描画を待ってから読む
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                var image = viewport.GetTexture().GetImage();

                var points = new List<object>();
                double maxDiff = 0;
                for (int i = 0; i < Width; i++)
                {
                    var c = image.GetPixel(i, 0);
                    int hi = Mathf.RoundToInt(c.R * 255f);
                    int lo = Mathf.RoundToInt(c.G * 255f);
                    double n = (hi * 256 + lo) / 65535.0;
                    double shaderH = n * 2 * limit - limit;

                    double x = i * 1.37 - 9.0;
                    double z = i * 0.61 + 2.0;
                    double coreH = WaterWave.Height(x, z, tf, WaterParams.Default);
                    double diff = Math.Abs(shaderH - coreH);
                    maxDiff = Math.Max(maxDiff, diff);
                    points.Add(new { i, x, z, core = coreH, shader = shaderH, diff, hi, lo });
                }

                bool passed = maxDiff <= Tolerance;
                allPassed &= passed;
                overallMax = Math.Max(overallMax, maxDiff);
                results.Add(new { t, passed, max_abs_diff = maxDiff, points });
                GD.Print($"water-parity t={t} max_abs_diff={maxDiff:E3} {(passed ? "一致" : "不一致")}");
            }

            var report = new
            {
                tolerance = Tolerance,
                height_limit = limit,
                passed = allPassed,
                max_abs_diff = overallMax,
                times = results,
            };
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, "water-parity.json"),
                JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"water-parity 結果: {(allPassed ? "一致" : "不一致")} max_abs_diff={overallMax:E3}");
            GetTree().Quit(allPassed ? ExitPass : ExitMismatch);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            GD.PushError($"water-parity が実行できない: {e.Message}");
            GetTree().Quit(ExitError);
        }
    }

    /// <summary>--out の後ろのパスを返す。無ければ例外。</summary>
    private static string OutDirFrom(string[] args)
    {
        int at = Array.IndexOf(args, "--out");
        if (at < 0 || at + 1 >= args.Length) throw new ArgumentException("--out <dir> が必要");
        return args[at + 1];
    }
}
