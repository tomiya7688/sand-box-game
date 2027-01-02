using System.Text.Json;

namespace SandBox.Core;

/// <summary>ブロック定義の shape 部分の読み込みと検証。</summary>
internal static class ShapeJson
{
    private static readonly string[] ShapeKeys = { "group", "facing", "center", "arms" };
    private static readonly string[] BoxKeys = { "min", "max" };
    private static readonly string[] ArmKeys = { "when", "min", "max" };
    private static readonly string[] WhenKeys = { "neighbor_group", "dir", "facing" };

    private static readonly Dictionary<string, Direction> Dirs = new()
    {
        ["north"] = Direction.North, ["east"] = Direction.East, ["south"] = Direction.South,
        ["west"] = Direction.West, ["up"] = Direction.Up, ["down"] = Direction.Down,
    };

    private static readonly Dictionary<string, Facing> Facings = new()
    {
        ["north"] = Facing.North, ["east"] = Facing.East, ["south"] = Facing.South, ["west"] = Facing.West,
    };

    /// <summary>
    /// 成功なら形を返す。失敗なら null を返し、理由を error に入れる。
    /// when.neighbor_group は、自分の group か knownGroups（登録済みブロックの group）に無ければ拒否する（Issue #72）。
    /// </summary>
    public static BlockShape? Parse(JsonElement el, out string error, IReadOnlySet<string>? knownGroups = null, List<string>? notes = null)
    {
        error = "";
        if (el.ValueKind != JsonValueKind.Object) { error = "shape がオブジェクトではありません"; return null; }
        if (JsonKeys.TryFindUnknown(el, ShapeKeys, out var unknown))
        { error = $"shape に未知のキーがあります: {unknown}"; return null; }
        // 重複したキーは後勝ちで片方が消えるので拒否する（min・max と同じ扱い）
        if (JsonKeys.TryFindDuplicate(el, out var dupShape))
        { error = $"shape の {dupShape} キーが重複しています（{dupShape} は 1 つだけ書いてください）"; return null; }

        if (!el.TryGetProperty("group", out var gEl) || gEl.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(gEl.GetString()))
        { error = "shape.group が無いか空です"; return null; }
        var group = gEl.GetString()!;

        bool hasFacing = false;
        // 任意キーの null は省略と同じ扱い（Issue #60）
        NoteIfNull(el, "facing", "shape", notes);
        if (el.TryGetProperty("facing", out var fEl) && fEl.ValueKind != JsonValueKind.Null)
        {
            if (fEl.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            { error = "shape.facing が真偽値ではありません"; return null; }
            hasFacing = fEl.GetBoolean();
        }

        if (!el.TryGetProperty("center", out var cEl)) { error = "shape.center がありません"; return null; }
        if (!ParseBox(cEl, BoxKeys, "shape.center", out var center, out error)) return null;

        var arms = new List<ShapeArm>();
        NoteIfNull(el, "arms", "shape", notes);
        if (el.TryGetProperty("arms", out var aEl) && aEl.ValueKind != JsonValueKind.Null)
        {
            if (aEl.ValueKind != JsonValueKind.Array) { error = "shape.arms が配列ではありません"; return null; }
            var armIndex = 0;
            foreach (var armEl in aEl.EnumerateArray())
            {
                var armLabel = $"shape.arms[{armIndex++}]";
                if (armEl.ValueKind != JsonValueKind.Object) { error = "arms の要素がオブジェクトではありません"; return null; }
                if (!ParseBox(armEl, ArmKeys, "arms の要素", out var part, out error)) return null;
                ArmCondition? when = null;
                NoteIfNull(armEl, "when", armLabel, notes);
                if (armEl.TryGetProperty("when", out var wEl) && wEl.ValueKind != JsonValueKind.Null)
                {
                    when = ParseWhen(wEl, group, knownGroups, notes, $"{armLabel}.when", out error);
                    if (when is null) return null;
                }
                arms.Add(new ShapeArm(when, part));
            }
        }
        return new BlockShape(group, hasFacing, center, arms);
    }

    private static ArmCondition? ParseWhen(JsonElement w, string ownGroup, IReadOnlySet<string>? knownGroups, List<string>? notes, string whenLabel, out string error)
    {
        error = "";
        if (w.ValueKind != JsonValueKind.Object) { error = "when がオブジェクトではありません"; return null; }
        if (JsonKeys.TryFindUnknown(w, WhenKeys, out var unknown))
        { error = $"when に未知のキーがあります: {unknown}"; return null; }
        // 重複したキーは後勝ちで片方が消えるので拒否する（min・max と同じ扱い）
        if (JsonKeys.TryFindDuplicate(w, out var dupWhen))
        { error = $"when の {dupWhen} キーが重複しています（{dupWhen} は 1 つだけ書いてください）"; return null; }
        if (!w.TryGetProperty("neighbor_group", out var ngEl) || ngEl.ValueKind != JsonValueKind.String || string.IsNullOrEmpty(ngEl.GetString()))
        { error = "when.neighbor_group が無いか空です"; return null; }
        var ng = ngEl.GetString()!;
        if (ng != ownGroup && (knownGroups is null || !knownGroups.Contains(ng)))
        { error = $"when.neighbor_group が登録されていないグループです: {ng}"; return null; }
        if (!w.TryGetProperty("dir", out var dEl) || dEl.ValueKind != JsonValueKind.String || !Dirs.TryGetValue(dEl.GetString()!, out var dir))
        { error = "when.dir が無いか不正です（north/east/south/west/up/down）"; return null; }
        Facing? nf = null;
        NoteIfNull(w, "facing", whenLabel, notes);
        if (w.TryGetProperty("facing", out var nfEl) && nfEl.ValueKind != JsonValueKind.Null)
        {
            if (nfEl.ValueKind != JsonValueKind.String || !Facings.TryGetValue(nfEl.GetString()!, out var f))
            { error = "when.facing が不正です（north/east/south/west）"; return null; }
            nf = f;
        }
        return new ArmCondition(ngEl.GetString()!, dir, nf);
    }

    // 任意キーの値が null のとき、省略と同じに扱ったうえで読み込みレポートに 1 件だけ残す（Issue #60）
    private static void NoteIfNull(JsonElement el, string key, string label, List<string>? notes)
    {
        if (notes is null || !el.TryGetProperty(key, out var v) || v.ValueKind != JsonValueKind.Null) return;
        notes.Add($"{label}.{key}: null は省略と同じ扱いにします");
    }

    private static bool ParseBox(JsonElement el, string[] allowed, string label, out Box box, out string error)
    {
        box = default;
        error = "";
        if (el.ValueKind != JsonValueKind.Object) { error = $"{label} がオブジェクトではありません"; return false; }
        if (JsonKeys.TryFindUnknown(el, allowed, out var unknown))
        { error = $"{label} に未知のキーがあります: {unknown}"; return false; }
        // 重複した min / max は後勝ちで片方が消えるので拒否する（BlockJson の color と同じ扱い）
        if (JsonKeys.TryFindDuplicate(el, out var dup))
        { error = $"{label} の {dup} キーが重複しています（{dup} は 1 つだけ書いてください）"; return false; }
        if (!TryVec(el, "min", label, out var min, out error)) return false;
        if (!TryVec(el, "max", label, out var max, out error)) return false;
        if (!(min.X < max.X && min.Y < max.Y && min.Z < max.Z))
        { error = $"{label} は全成分で min < max である必要があります"; return false; }
        box = new Box(min, max);
        return true;
    }

    private static bool TryVec(JsonElement el, string key, string label, out Vec3 v, out string error)
    {
        v = default;
        error = "";
        if (!el.TryGetProperty(key, out var arr) || arr.ValueKind != JsonValueKind.Array || arr.GetArrayLength() != 3)
        { error = $"{label}.{key} が無いか 3 要素の配列ではありません"; return false; }
        var c = new float[3];
        int i = 0;
        foreach (var e in arr.EnumerateArray())
        {
            if (e.ValueKind != JsonValueKind.Number || !e.TryGetSingle(out var f) || float.IsNaN(f) || f < 0f || f > 1f)
            { error = $"{label}.{key} の要素は 0〜1 の数値である必要があります"; return false; }
            c[i++] = f;
        }
        v = new Vec3(c[0], c[1], c[2]);
        return true;
    }
}
