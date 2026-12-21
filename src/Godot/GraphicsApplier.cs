using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>グラフィックプリセットを Viewport と太陽の光へ当てる。</summary>
public static class GraphicsApplier
{
    /// <summary>
    /// プリセットを Viewport と太陽へ当てる。sun が null なら影は触らない。env が null でなければ Glow をプリセットに従わせる。
    /// 影の解像度は全 Viewport 共通の指向性影アトラスで設定する。
    /// </summary>
    public static void Apply(GraphicsPreset preset, Viewport viewport, DirectionalLight3D? sun, Godot.Environment? env = null)
    {
        // 実験用（草の横線の切り分け）。通常の起動では環境変数は未設定。
        var msaaOverride = System.Environment.GetEnvironmentVariable("SANDBOX_MSAA_EXP");
        var msaa = int.TryParse(msaaOverride, out var m) && (m is 0 or 2 or 4) ? m : preset.Msaa;
        viewport.Msaa3D = MsaaFor(msaa);
        viewport.ScreenSpaceAA = preset.Fxaa
            ? Viewport.ScreenSpaceAAEnum.Fxaa
            : Viewport.ScreenSpaceAAEnum.Disabled;
        viewport.Scaling3DScale = preset.RenderScale;
        if (env is not null) EnvironmentBuilder.ApplyGlow(env, preset.GlowEnabled);

        if (sun is null) return;
        sun.ShadowEnabled = preset.ShadowsEnabled;
        sun.DirectionalShadowMaxDistance = preset.ShadowMaxDistance;
        RenderingServer.DirectionalShadowAtlasSetSize(preset.ShadowAtlasSize, false);
    }

    /// <summary>MSAA の整数（0/2/4）を列挙へ対応づける。不正値は Disabled。</summary>
    internal static Viewport.Msaa MsaaFor(int msaa) => msaa switch
    {
        2 => Viewport.Msaa.Msaa2X,
        4 => Viewport.Msaa.Msaa4X,
        _ => Viewport.Msaa.Disabled,
    };
}
