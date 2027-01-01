using SandBox.Core;

namespace Core.Tests;

/// <summary>テスト用: 平らな地形の石・土・草の名前（本体 mod の base の定義と同じ）。</summary>
internal static class FlatTestNames
{
    public static readonly SurfaceBlockNames Base = new("base:stone", "base:dirt", "base:grass");
}
