namespace SandBox.Core;

/// <summary>
/// 構造物の予告（半透明のゴースト）の判定を、いつ作り直すかの決まり。Godot 非依存。
/// 判定（StructurePlacer.Check）は重いので、位置・形が変わったとき、または一定時間たったときだけ行う。
/// 結果は、直前の位置・形のものとしてしか使わない。予告を隠した後や、アートエディタの開閉の後は Forget() で捨て、必ず作り直す（#136）。
/// </summary>
public sealed class StructureGhostCheck
{
    /// <summary>同じ位置でも、この秒数たったら判定し直す。</summary>
    public const double RecheckSeconds = 0.2;

    /// <summary>直近に判定した位置。無ければ null。</summary>
    public WorldPos? Target { get; private set; }

    /// <summary>直近の判定結果。判定できなかった、または捨てた後は null。</summary>
    public PlaceResult? Result { get; private set; }

    private double _elapsed;

    /// <summary>経過時間を足す。</summary>
    public void Advance(double delta) => _elapsed += delta;

    /// <summary>今この位置で判定し直すべきか。形が変わった、位置が変わった、捨てた後、または一定時間たったとき true。</summary>
    public bool NeedsCheck(WorldPos target, bool shapeChanged) =>
        shapeChanged || Target != target || _elapsed >= RecheckSeconds;

    /// <summary>判定結果を覚える（判定できなかったなら result は null）。経過時間はここで 0 に戻す。</summary>
    public void Store(WorldPos target, PlaceResult? result)
    {
        Target = target;
        Result = result;
        _elapsed = 0;
    }

    /// <summary>覚えている位置と結果を捨てる。次の NeedsCheck は必ず true になる。</summary>
    public void Forget()
    {
        Target = null;
        Result = null;
    }
}
