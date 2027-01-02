using System;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>Main に渡す起動設定。既定値は通常起動と同じ。環境変数や引数の読み取りは持たない。</summary>
public sealed record GameConfig
{
    /// <summary>mod の置き場。null なら ContentRoot の mods。</summary>
    public string? ModsDir { get; init; }
    /// <summary>アートの保存先。null なら ContentRoot。</summary>
    public string? ArtRootDir { get; init; }
    /// <summary>保存の親フォルダ（world などを作る場所）。null なら user:// の実パス。</summary>
    public string? SaveRootDir { get; init; }
    /// <summary>true ならプレイヤーのテンプレートを読まず、グラフィック設定を読み書きしない（確認用の起動）。</summary>
    public bool Isolated { get; init; }
    /// <summary>Isolated のときに当てるプリセット。</summary>
    public GraphicsPresetId IsolatedPreset { get; init; } = GraphicsPresetId.Medium;
    /// <summary>ワールド生成器の差し替え口（開発用）。null なら通常の平らな地面。</summary>
    public Func<BlockRegistry, IWorldGenerator>? WorldGeneratorFactory { get; init; }
    /// <summary>台本ハーネスなど開発用の後付けのための口。</summary>
    public Action<Main>? OnReady { get; init; }
}
