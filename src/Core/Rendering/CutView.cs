using System;
using System.Collections;
using System.Collections.Generic;

namespace SandBox.Core;

/// <summary>
/// 断面ビューの状態。Level（表示する最上段の Y）より上を隠す。表示だけで、データ・保存・当たり判定には関わらない。Godot 非依存。
/// 既定は断面なし。Version は変わるたびに増え、見る側がメッシュを作り直す時期の判定に使う。
/// </summary>
public sealed class CutView
{
    /// <summary>表示する最上段の Y。断面なしなら null。</summary>
    public int? Level { get; private set; }

    public bool Enabled => Level is not null;

    /// <summary>Level が変わるたびに増える。</summary>
    public int Version { get; private set; }

    /// <summary>断面を切り替える。切ったときは eyeY の段で入れる。戻り値は切り替え後に断面が有効か。</summary>
    public bool Toggle(int eyeY)
    {
        if (Level is not null)
        {
            Set(null);
            return false;
        }
        Set(eyeY);
        return true;
    }

    /// <summary>マス p が断面で隠れるか（断面が有効で、段より上）。隠れたマスは描画にも視線判定にも出さない。データは変えない。</summary>
    public bool Hides(WorldPos p) => Level is int l && p.Y > l;

    /// <summary>表示の段を delta（正で上へ）だけ動かす。断面が無効なら何もしない。世界の高さの外へは出ない。</summary>
    public void Move(int delta)
    {
        if (Level is int l) Set(l + delta);
    }

    private void Set(int? level)
    {
        int? next = level is int v ? Math.Clamp(v, 0, Chunk.Height - 1) : null;
        if (next == Level) return;
        Level = next;
        Version++;
    }
}

/// <summary>
/// メッシャーに渡す「隠すマスの集合」。断面が有効なら Level より上のマスを隠し、それ以外は内側の集合（移動中のブロックなど）と同じ。
/// メッシャーは Contains だけを使う。列挙と Count は内側の集合のままで、断面の分は含まない。
/// </summary>
public sealed class CutHiddenCells : IReadOnlySet<WorldPos>
{
    private readonly CutView _cut;
    private readonly IReadOnlySet<WorldPos> _inner;

    public CutHiddenCells(CutView cut, IReadOnlySet<WorldPos> inner)
    {
        _cut = cut ?? throw new ArgumentNullException(nameof(cut));
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    }

    public bool Contains(WorldPos p) => _cut.Hides(p) || _inner.Contains(p);

    public int Count => _inner.Count;

    public IEnumerator<WorldPos> GetEnumerator() => _inner.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public bool IsProperSubsetOf(IEnumerable<WorldPos> other) => _inner.IsProperSubsetOf(other);

    public bool IsProperSupersetOf(IEnumerable<WorldPos> other) => _inner.IsProperSupersetOf(other);

    public bool IsSubsetOf(IEnumerable<WorldPos> other) => _inner.IsSubsetOf(other);

    public bool IsSupersetOf(IEnumerable<WorldPos> other) => _inner.IsSupersetOf(other);

    public bool Overlaps(IEnumerable<WorldPos> other) => _inner.Overlaps(other);

    public bool SetEquals(IEnumerable<WorldPos> other) => _inner.SetEquals(other);
}
