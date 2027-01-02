namespace SandBox.Core;

/// <summary>RGB色。Godot の Color に依存しないため Core 内で定義する。</summary>
public readonly record struct Color32(byte R, byte G, byte B);

/// <summary>ブロックの性質（名前、不透明か、色、任意の行動定義 ID、任意の接続形状、任意の模様名、動かせるか、液体か、任意の面ごとの模様、任意の表示名、光の強さ）。Light は 0（光らない）〜15。FallMultiplier は落下ダメージの係数（着地したブロックに掛ける。既定 1。#467）。RandomTick はランダムティックの規則（#475, #350）。</summary>
public record BlockDefinition(string Name, bool IsOpaque, Color32 Color, string? Behavior = null, BlockShape? Shape = null, string? Texture = null, bool Movable = true, bool Liquid = false, BlockFaceTextures? Faces = null, string? DisplayName = null, bool? Translucent = null, bool Unbreakable = false, int Light = 0, bool Collides = true, float CollisionHeight = 0f, bool Climbable = false, double FallMultiplier = 1.0, IReadOnlyList<RandomTickRule>? RandomTick = null)
{
    /// <summary>
    /// アルファで混ぜて描く（向こうが透けて見える）なら真。指定が無ければ偽（今まで通り切り抜きで描く。#158）。
    /// </summary>
    public bool IsTranslucent => Translucent ?? false;

    /// <summary>Texture が絵（"art:" の後ろの名前が有効）なら真。</summary>
    public bool IsArtTexture => TextureAtlasLayout.IsArt(Texture);

    /// <summary>
    /// 面の texture 名。Faces でその面が指定されていればそれ、無ければ Texture、それも無ければ既定の模様。
    /// </summary>
    public string TextureFor(BlockFace face) =>
        Faces?.For(face) ?? Texture ?? TextureAtlasLayout.DefaultPattern;

    /// <summary>その面の texture が絵（"art:" の後ろの名前が有効）なら真。</summary>
    public bool IsArtFor(BlockFace face) => TextureAtlasLayout.IsArt(TextureFor(face));

    /// <summary>
    /// 全面の絵の名前（"art:" を除いた名前）を、Top → Side → Bottom → Texture の順に重複なしで返す（3 面が揃えば Texture は除く）。
    /// 絵でない texture（模様名や無効な名前）は含まない。
    /// </summary>
    public IEnumerable<string> ArtNamesUsed()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        // 3 面が揃っていれば Texture は描画に使われないので数えない（TextureFor と同じ判定）。
        bool facesFull = Faces is { Top: not null, Side: not null, Bottom: not null };
        var candidates = new[] { Faces?.Top, Faces?.Side, Faces?.Bottom, facesFull ? null : Texture };
        foreach (var texture in candidates)
        {
            if (!TextureAtlasLayout.IsArt(texture)) continue;
            string name = texture!.Substring(TextureAtlasLayout.ArtPrefix.Length);
            if (seen.Add(name)) yield return name;
        }
    }
}
