namespace SandBox.Core;

/// <summary>グラフィック設定のプリセット ID。</summary>
public enum GraphicsPresetId { Low, Medium, High }

/// <summary>
/// 1 つのプリセットの値。影が無効（ShadowsEnabled が false）のプリセットでも、
/// 影の値は保持するが描画では使われない。
/// </summary>
public sealed record GraphicsPreset(
    GraphicsPresetId Id,
    int ViewDistanceChunks,
    bool ShadowsEnabled,
    int ShadowAtlasSize,
    float ShadowMaxDistance,
    int Msaa,
    bool Fxaa,
    float RenderScale,
    int MaxRebuildPerFrame,
    int MaxGeneratePerFrame,
    bool GlowEnabled);
