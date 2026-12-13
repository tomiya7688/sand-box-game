namespace SandBox.Core.Art;

/// <summary>
/// atlas に置く絵 1 枚。Name は <c>art:</c> を除いた名前、Size は絵の辺（16・32・64 のいずれか）、
/// Rgba は Size × Size の行優先 RGBA（Size × Size × 4 バイト）。
/// 辺は省略できない（既定値を置くと、32 の絵を黙って 16 として扱ってしまうため）。
/// 検証は <see cref="TextureAtlasLayout.BuildRgba"/> で行う。
/// </summary>
public sealed record ArtTile(string Name, byte[] Rgba, int Size);
