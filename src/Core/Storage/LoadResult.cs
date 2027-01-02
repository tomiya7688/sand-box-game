namespace SandBox.Core;

/// <summary>チャンク読み込みの結果。Corrupt の場合 Chunk は null。</summary>
public readonly record struct LoadResult(Chunk? Chunk, IReadOnlyList<string> Warnings, bool Corrupt);
