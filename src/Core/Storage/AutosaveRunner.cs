using System.Collections.Generic;

namespace SandBox.Core;

/// <summary>定期保存1回分の結果。Message は画面（HUD）に出す文。失敗が無ければ null。</summary>
public sealed record AutosaveResult(IReadOnlyList<ChunkPos> Failed, string? Message);

/// <summary>
/// 定期保存の1回分を行い、失敗を画面に出す文を組み立てる。Godot に依存しない。
/// ダーティなチャンクを1つずつ保存し、失敗したチャンクは SaveDirty を残したまま次へ進む。
/// </summary>
public sealed class AutosaveRunner
{
    /// <summary>
    /// 1回の保存を行う。maxChunks で1回の保存数を制限できる（残りは次回へ持ち越す）。
    /// </summary>
    public AutosaveResult Run(World world, WorldSaveService save, BlockRegistry registry, int maxChunks)
    {
        var targets = new List<Chunk>();
        foreach (var c in world.LoadedChunks)
        {
            if (targets.Count >= maxChunks) break;
            if (c.SaveDirty) targets.Add(c);
        }

        var failed = new List<ChunkPos>();
        foreach (var c in targets)
        {
            try { save.SaveChunk(c, registry); }
            catch (IOException) { failed.Add(c.Pos); }
            catch (UnauthorizedAccessException) { failed.Add(c.Pos); }
            catch (ArgumentException) { failed.Add(c.Pos); }
        }

        return new AutosaveResult(failed, FailureMessage(failed));
    }

    // 失敗が1件なら位置を、複数なら先頭と件数を書く。失敗が無ければ null
    private static string? FailureMessage(IReadOnlyList<ChunkPos> failed)
    {
        if (failed.Count == 0) return null;
        if (failed.Count == 1) return $"チャンク {failed[0]} の保存に失敗した。次回再試行する。";
        return $"チャンク {failed[0]} など {failed.Count} 件の保存に失敗した。次回再試行する。";
    }
}
