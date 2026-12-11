namespace SandBox.Core;

/// <summary>2 次元の値（UV 用）。X = U、Y = V（V は画像の上から下）。</summary>
public readonly record struct Vec2(float X, float Y);
