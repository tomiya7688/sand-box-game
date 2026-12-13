namespace SandBox.Core.Art;

// 既定のパレット（16 色、不透明）。先頭は黒、2 番目は白、残りは模様向けの色。
public static class ArtPalette
{
    public static IReadOnlyList<ArtColor> Default { get; } = new ArtColor[]
    {
        new(0, 0, 0),         // 黒
        new(255, 255, 255),   // 白
        new(110, 78, 50),     // 土
        new(70, 48, 30),      // 濃い土
        new(128, 128, 128),   // 石
        new(84, 84, 84),      // 濃い石
        new(176, 176, 176),   // 明るい石
        new(88, 160, 60),     // 草
        new(48, 108, 40),     // 濃い草
        new(160, 120, 70),    // 木
        new(104, 72, 36),     // 濃い木
        new(226, 208, 140),   // 砂
        new(60, 110, 200),    // 水
        new(150, 190, 240),   // 明るい水
        new(200, 50, 40),     // 赤
        new(240, 200, 50),    // 黄
    };
}
