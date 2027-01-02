using System;
using System.Collections.Generic;
using Godot;
using SandBox.Core;
using SandBox.Core.Art;

namespace SandBox.GodotLayer;

/// <summary>mod の PNG を読み、atlas に置く絵（<see cref="ArtTile"/>）にする。辺は PNG の実寸（16・32・64 の正方形）。</summary>
public static class ArtTileLoader
{
    /// <summary>
    /// names の順に絵を返す。パスが無い・読めない・正方形でない・16/32/64 でない場合は警告して
    /// (232,232,232,255) の灰色の絵（辺 <see cref="ArtCanvas.MinSize"/>）にする（読み込みは落とさない）。
    /// </summary>
    public static IReadOnlyList<ArtTile> Load(IReadOnlyList<string> names, IReadOnlyDictionary<string, string> paths, Action<string>? warn = null)
    {
        var result = new List<ArtTile>(names.Count);
        foreach (string name in names)
        {
            ArtTile? tile = null;
            if (!paths.TryGetValue(name, out string? path))
            {
                (warn ?? GD.PushWarning)($"art:{name} の PNG が見つかりません。灰色の絵にします。");
            }
            else
            {
                tile = TryRead(name, path, warn ?? GD.PushWarning);
            }
            result.Add(tile ?? Fallback(name));
        }
        return result;
    }

    private static ArtTile? TryRead(string name, string path, Action<string> warn)
    {
        var image = Image.LoadFromFile(path);
        if (image is null || image.IsEmpty())
        {
            warn($"art:{name} の PNG を読めません: {path}。灰色の絵にします。");
            return null;
        }
        image.Convert(Image.Format.Rgba8);
        int width = image.GetWidth();
        int height = image.GetHeight();
        if (width != height || !ArtCanvas.IsAllowedSize(width))
        {
            warn($"art:{name} の PNG が 16/32/64 の正方形ではありません ({width}x{height}): {path}。灰色の絵にします。");
            return null;
        }
        byte[] data = image.GetData();
        if (data.Length != width * height * 4)
        {
            warn($"art:{name} の PNG の画素数が不正です: {path}。灰色の絵にします。");
            return null;
        }
        return new ArtTile(name, data, width);
    }

    // 灰色の絵。辺は最小の 16 にする（PNG の実寸を読めないときの代わり）。
    private static ArtTile Fallback(string name)
    {
        int size = ArtCanvas.MinSize;
        var rgba = new byte[size * size * 4];
        for (int i = 0; i < rgba.Length; i += 4)
        {
            rgba[i] = 232;
            rgba[i + 1] = 232;
            rgba[i + 2] = 232;
            rgba[i + 3] = 255;
        }
        return new ArtTile(name, rgba, size);
    }
}
