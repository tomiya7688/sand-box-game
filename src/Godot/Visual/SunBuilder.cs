using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>太陽の色・エネルギー・向きを VisualPalette から当てる。影は GraphicsApplier の持ち分なので触らない。</summary>
public static class SunBuilder
{
    public static void Apply(DirectionalLight3D sun)
    {
        sun.LightColor = EnvironmentBuilder.ToColor(VisualPalette.Sun);
        sun.LightEnergy = VisualPalette.SunEnergy;

        // 影の細部。ShadowEnabled と最大距離は GraphicsApplier が当てる（ここでは有効・無効を変えない）。
        sun.DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal;
        sun.ShadowBias = VisualPalette.ShadowBias;
        sun.ShadowNormalBias = VisualPalette.ShadowNormalBias;
        sun.ShadowBlur = VisualPalette.ShadowBlur;

        var l = VisualPalette.SunDirection;
        // 光は太陽へ向かう向き L の逆（-L）へ進む。位置は変えない。
        var basis = Basis.LookingAt(-new Vector3(l.X, l.Y, l.Z));
        sun.Transform = new Transform3D(basis, sun.Transform.Origin);
    }
}
