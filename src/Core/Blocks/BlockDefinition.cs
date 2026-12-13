namespace SandBox.Core;

/// <summary>RGB色。Godot の Color に依存しないため Core 内で定義する。</summary>
public readonly record struct Color32(byte R, byte G, byte B);

/// <summary>ブロックの性質（名前、不透明か、色、任意の行動定義 ID、任意の接続形状、任意の模様名、動かせるか、液体か）。</summary>
public record BlockDefinition(string Name, bool IsOpaque, Color32 Color, string? Behavior = null, BlockShape? Shape = null, string? Texture = null, bool Movable = true, bool Liquid = false)
{
    /// <summary>Texture が絵（"art:" の後ろの名前が有効）なら真。</summary>
    public bool IsArtTexture => TextureAtlasLayout.IsArt(Texture);
}
