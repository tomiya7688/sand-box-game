namespace SandBox.Core;

/// <summary>チャンクを生成する。同じシードと座標からは必ず同じ結果を返すこと（決定論的）。</summary>
public interface IWorldGenerator
{
    Chunk Generate(ChunkPos pos, long seed);
}
