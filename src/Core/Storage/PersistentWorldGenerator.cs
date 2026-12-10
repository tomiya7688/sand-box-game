namespace SandBox.Core;

/// <summary>保存済みチャンクがあればそれを返し、無い・壊れている場合はフォールバック生成器で作る。</summary>
public sealed class PersistentWorldGenerator : IWorldGenerator
{
    private readonly WorldSaveService _save;
    private readonly BlockRegistry _registry;
    private readonly IWorldGenerator _fallback;
    private readonly List<string> _warnings = new();

    public PersistentWorldGenerator(WorldSaveService save, BlockRegistry registry, IWorldGenerator fallback)
    {
        _save = save;
        _registry = registry;
        _fallback = fallback;
    }

    /// <summary>読込時に出た警告（破損ファイル・未登録ブロックなど）。呼び出し側がログへ出す。</summary>
    public IReadOnlyList<string> Warnings => _warnings;

    public Chunk Generate(ChunkPos pos, long seed)
    {
        var result = _save.LoadChunk(pos, _registry);
        _warnings.AddRange(result.Warnings);
        if (result.Chunk != null && !result.Corrupt) return result.Chunk;

        if (result.Corrupt)
            _warnings.Add($"チャンク {pos} のファイルが破損しているため、メモリ上で再生成した（ファイルは変更しない）。");
        var generated = _fallback.Generate(pos, seed);
        // 破損時は SaveDirty を下ろす（新規チャンクは既定で true）。プレイヤーが編集するまでファイルは置き換わらない
        if (result.Corrupt) generated.SaveDirty = false;
        return generated;
    }
}
