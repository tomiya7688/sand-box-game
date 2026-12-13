using System;
using System.Collections.Generic;
using Godot;
using SandBox.Core;
using SandBox.Core.Art;

namespace SandBox.GodotLayer;

/// <summary>mod の PNG（16x16）を読み、atlas に置く絵（<see cref="ArtTile"/>）にする。</summary>
public static class ArtTileLoader
{
    private const int Size = TextureAtlasLayout.TileSize;

    /// <summary>
    /// names の順に絵を返す。パスが無い・読めない・16x16 でない場合は警告して
    /// (232,232,232,255) の灰色の升にする（読み込みは落とさない）。
    /// </summary>
    public static IReadOnlyList<ArtTile> Load(IReadOnlyList<string> names, IReadOnlyDictionary<string, string> paths)
    {
        var result = new List<ArtTile>(names.Count);
        foreach (string name in names)
        {
            byte[]? rgba = null;
            if (!paths.TryGetValue(name, out string? path))
            {
                GD.PushWarning($"art:{name} の PNG が見つかりません。灰色の升にします。");
            }
            else
            {
                rgba = TryRead(name, path);
            }
            result.Add(new ArtTile(name, rgba ?? Fallback()));
        }
        return result;
    }

    private static byte[]? TryRead(string name, string path)
    {
        var image = Image.LoadFromFile(path);
        if (image is null || image.IsEmpty())
        {
            GD.PushWarning($"art:{name} の PNG を読めません: {path}。灰色の升にします。");
            return null;
        }
        image.Convert(Image.Format.Rgba8);
        if (image.GetWidth() != Size || image.GetHeight() != Size)
        {
            GD.PushWarning($"art:{name} の PNG が {Size}x{Size} ではありません ({image.GetWidth()}x{image.GetHeight()}): {path}。灰色の升にします。");
            return null;
        }
        byte[] data = image.GetData();
        if (data.Length != Size * Size * 4)
        {
            GD.PushWarning($"art:{name} の PNG の画素数が不正です: {path}。灰色の升にします。");
            return null;
        }
        return data;
    }

    private static byte[] Fallback()
    {
        var rgba = new byte[Size * Size * 4];
        for (int i = 0; i < rgba.Length; i += 4)
        {
            rgba[i] = 232;
            rgba[i + 1] = 232;
            rgba[i + 2] = 232;
            rgba[i + 3] = 255;
        }
        return rgba;
    }
}
