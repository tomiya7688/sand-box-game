using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>全位置で空のチャンクを返す生成器（開発用。台本の setup.floor = none）。</summary>
public sealed class EmptyWorldGenerator : IWorldGenerator
{
    public Chunk Generate(ChunkPos pos, long seed) => new Chunk(pos);
}
