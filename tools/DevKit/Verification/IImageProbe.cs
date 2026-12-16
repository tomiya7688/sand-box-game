namespace SandBox.Core;

/// <summary>画素の期待値の評価に必要な、撮った画像と投影。</summary>
public interface IImageProbe
{
    /// <summary>今撮った画像。無ければ null。</summary>
    PixelBuffer? Screen();

    /// <summary>今より前に撮った snapName の画像。無ければ null。</summary>
    PixelBuffer? Previous(string snapName);

    /// <summary>ワールド座標を画面の画素へ投影する。カメラの後ろ・画面外は null。</summary>
    (int X, int Y)? ProjectToScreen(WorldPoint p);
}
