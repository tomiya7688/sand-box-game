namespace SandBox.Core.Art;

/// <summary>
/// atlas に置く絵 1 枚。Name は <c>art:</c> を除いた名前、Rgba は 16 × 16 の行優先 RGBA（1024 バイト）。
/// </summary>
public sealed record ArtTile(string Name, byte[] Rgba);
