using System.Text.Json;

namespace SandBox.Core;

/// <summary>アニメーション JSON の読み込みと検証。未知のキーを含め、違反は定義ごと捨てる。誤りの警告にはルートからの JSON パスを付ける。</summary>
internal static class AnimationJson
{
    /// <summary>先頭が 0・末尾が duration の判定に使う許容誤差。</summary>
    public const float Tolerance = 1e-4f;

    /// <summary>duration の許容範囲（秒）。これより短いと周回で姿勢が揺れ、長いと実質動かない（Issue #107）。</summary>
    public const float MinDuration = 0.01f;
    public const float MaxDuration = 3600f;

    private static readonly string[] Allowed = { "id", "duration", "loop", "keyframes", "pivot" };
    private static readonly string[] KeyframeAllowed = { "time", "position", "rotation", "scale", "ease" };
    private static readonly string[] OptionalKeyframeKeys = { "position", "rotation", "scale", "ease" };

    public static AnimationDefinition? Parse(string json, out string error, List<string>? notes = null)
    {
        error = "";
        try
        {
            using var doc = JsonDocument.Parse(json);
            // 入れ子の重複キーは後勝ちで黙って捨てられるので拒否する（ルートの重複は下で警告のみ・#132）
            var dupError = BehaviorJson.FindDuplicateKey(json, skipRoot: true);
            if (dupError is not null) { error = dupError; return null; }
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) { error = "ルートがオブジェクトではありません"; return null; }
            if (JsonKeys.TryFindUnknown(root, Allowed, out var unknownKey))
            { error = JsonPath.Error("", $"未知のキーです: {unknownKey}"); return null; }
            // 重複したキーは後勝ちで黙って片方が消えるので拒否する（Issue #194 項目 1。ShapeJson と同じ扱い）
            if (JsonKeys.TryFindDuplicate(root, out var dupKey))
            { error = JsonPath.Error("", $"キーが重複しています: {dupKey}（1 つだけ書いてください）"); return null; }

            if (!root.TryGetProperty("id", out var idEl) || idEl.ValueKind != JsonValueKind.String)
            { error = JsonPath.Error("id", "id が無いか文字列ではありません"); return null; }
            var id = idEl.GetString();
            if (!NamespacedId.TryParse(id, out _)) { error = JsonPath.Error("id", $"不正な ID です: {id}"); return null; }

            // 型・範囲・符号の誤りを区別して伝える（Issue #194 項目 3）
            if (!root.TryGetProperty("duration", out var durEl) || durEl.ValueKind != JsonValueKind.Number)
            { error = JsonPath.Error("duration", "duration は数値である必要があります"); return null; }
            if (!TryFloat(durEl, out var duration))
            { error = JsonPath.Error("duration", "duration が扱える範囲を超えています"); return null; }
            if (duration <= 0f)
            { error = JsonPath.Error("duration", "duration は正の数である必要があります"); return null; }
            // 極端に短い・長い duration は周回の揺れや、動かないアニメーションになるので拒否する（Issue #107）
            if (duration < MinDuration || duration > MaxDuration)
            { error = JsonPath.Error("duration", $"duration は {MinDuration}〜{MaxDuration} 秒の範囲である必要があります"); return null; }

            // 任意キーの null は省略と同じ扱いにして、警告を 1 件残す（Issue #60）
            BehaviorJson.NoteIfNull(root, "loop", "", notes);
            BehaviorJson.NoteIfNull(root, "pivot", "", notes);

            var loop = false;
            if (root.TryGetProperty("loop", out var loopEl) && loopEl.ValueKind != JsonValueKind.Null)
            {
                if (loopEl.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                { error = JsonPath.Error("loop", "loop が真偽値ではありません"); return null; }
                loop = loopEl.GetBoolean();
            }

            if (!TryPivot(root, out var pivot, out error)) return null;

            if (!root.TryGetProperty("keyframes", out var kfEl) || kfEl.ValueKind != JsonValueKind.Array || kfEl.GetArrayLength() == 0)
            { error = JsonPath.Error("keyframes", "keyframes が無いか空の配列ではありません"); return null; }

            var frames = new List<Keyframe>();
            var ki = 0;
            foreach (var k in kfEl.EnumerateArray())
            {
                var frame = ParseKeyframe(k, JsonPath.Index("keyframes", ki++), notes, out error);
                if (frame is null) return null;
                frames.Add(frame.Value);
            }

            for (var i = 1; i < frames.Count; i++)
            {
                if (frames[i].Time == frames[i - 1].Time)
                { error = JsonPath.Error(JsonPath.Prop(JsonPath.Index("keyframes", i), "time"), $"keyframes に同じ time の keyframe が重複しています（time: {frames[i].Time.ToString(System.Globalization.CultureInfo.InvariantCulture)}）"); return null; }
                if (frames[i].Time < frames[i - 1].Time)
                { error = JsonPath.Error(JsonPath.Prop(JsonPath.Index("keyframes", i), "time"), "keyframes が time の昇順ではありません"); return null; }
            }
            // 許容差は duration に比例して縮める。短い duration で絶対 1e-4 は緩すぎる（Issue #137 項目 2）
            var tolerance = MathF.Min(Tolerance, duration * 1e-3f);
            if (MathF.Abs(frames[0].Time) > tolerance)
            { error = JsonPath.Error(JsonPath.Prop(JsonPath.Index("keyframes", 0), "time"), "先頭の keyframe の time が 0 ではありません"); return null; }
            if (MathF.Abs(frames[^1].Time - duration) > tolerance)
            { error = JsonPath.Error(JsonPath.Prop(JsonPath.Index("keyframes", frames.Count - 1), "time"), "末尾の keyframe の time が duration と一致しません"); return null; }

            // loop の末尾→先頭の区間は補間されず、周回の境目で姿勢が跳ぶ。挙動は変えず警告だけ出す（Issue #156 項目 1）
            if (loop && !SamePose(frames[0], frames[^1]))
                notes?.Add(JsonPath.Error("loop", "loop の末尾の姿勢と先頭の姿勢が違うため、周回の境目で姿勢が跳びます（その区間は補間されません）"));

            return new AnimationDefinition(id!, duration, loop, frames, pivot);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            error = "JSON 不正: " + ex.Message;
            return null;
        }
    }

    // 見た目が同じかを判定する。回転は 360 度の整数倍を同じとみなす（0 度と 360 度は同じ姿勢）。
    private static bool SamePose(Keyframe a, Keyframe b) =>
        a.Position == b.Position && a.Scale == b.Scale
        && SameAngle(a.Rotation.X, b.Rotation.X) && SameAngle(a.Rotation.Y, b.Rotation.Y) && SameAngle(a.Rotation.Z, b.Rotation.Z);

    private static bool SameAngle(float a, float b)
    {
        var d = MathF.Abs((a - b) % 360f);
        return d < 1e-3f || 360f - d < 1e-3f;
    }

    private static Keyframe? ParseKeyframe(JsonElement el, string path, List<string>? notes, out string error)
    {
        error = "";
        if (el.ValueKind != JsonValueKind.Object) { error = JsonPath.Error(path, "keyframe がオブジェクトではありません"); return null; }
        if (JsonKeys.TryFindUnknown(el, KeyframeAllowed, out var unknownKey))
        { error = JsonPath.Error(path, $"未知のキーです: {unknownKey}"); return null; }
        if (!el.TryGetProperty("time", out var tEl) || !TryFloat(tEl, out var time))
        { error = JsonPath.Error(JsonPath.Prop(path, "time"), "keyframe の time が無いか数値ではありません"); return null; }

        foreach (var key in OptionalKeyframeKeys) BehaviorJson.NoteIfNull(el, key, path, notes);
        if (!TryVec(el, path, "position", new Vec3(0, 0, 0), out var pos, out error)) return null;
        if (!TryVec(el, path, "rotation", new Vec3(0, 0, 0), out var rot, out error)) return null;
        if (!TryVec(el, path, "scale", new Vec3(1, 1, 1), out var scale, out error)) return null;
        if (!TryEase(el, path, out var ease, out error)) return null;
        return new Keyframe(time, pos, rot, scale, ease);
    }

    // ease は省略・null なら linear。最後のキーフレームの ease も同じ規則で読む（警告はしない）。
    private static bool TryEase(JsonElement el, string path, out Ease ease, out string error)
    {
        error = "";
        ease = Ease.Linear;
        if (!el.TryGetProperty("ease", out var v) || v.ValueKind == JsonValueKind.Null) return true;
        if (v.ValueKind == JsonValueKind.String)
        {
            switch (v.GetString())
            {
                case "linear": ease = Ease.Linear; return true;
                case "in": ease = Ease.In; return true;
                case "out": ease = Ease.Out; return true;
                case "in_out": ease = Ease.InOut; return true;
            }
        }
        error = JsonPath.Error(JsonPath.Prop(path, "ease"), "ease は linear / in / out / in_out のいずれかである必要があります");
        return false;
    }

    // pivot は省略・null なら既定値（null）。各成分は 0〜1 の有限な数。
    private static bool TryPivot(JsonElement root, out Vec3? pivot, out string error)
    {
        error = "";
        pivot = null;
        if (!root.TryGetProperty("pivot", out var v) || v.ValueKind == JsonValueKind.Null) return true;
        if (v.ValueKind != JsonValueKind.Array || v.GetArrayLength() != 3)
        { error = JsonPath.Error("pivot", "pivot は 3 要素の配列である必要があります"); return false; }
        var n = new float[3];
        var i = 0;
        foreach (var c in v.EnumerateArray())
        {
            var p = JsonPath.Index("pivot", i);
            if (!TryFloat(c, out n[i])) { error = JsonPath.Error(p, "pivot の要素が数値ではありません"); return false; }
            if (n[i] < 0f || n[i] > 1f) { error = JsonPath.Error(p, "pivot の各成分は 0〜1 の範囲である必要があります"); return false; }
            i++;
        }
        pivot = new Vec3(n[0], n[1], n[2]);
        return true;
    }

    private static bool TryVec(JsonElement el, string path, string name, Vec3 fallback, out Vec3 result, out string error)
    {
        error = "";
        result = fallback;
        if (!el.TryGetProperty(name, out var v) || v.ValueKind == JsonValueKind.Null) return true;
        var vecPath = JsonPath.Prop(path, name);
        if (v.ValueKind != JsonValueKind.Array || v.GetArrayLength() != 3)
        { error = JsonPath.Error(vecPath, $"{name} は 3 要素の配列である必要があります"); return false; }
        var n = new float[3];
        var i = 0;
        foreach (var c in v.EnumerateArray())
        {
            if (!TryFloat(c, out n[i++])) { error = JsonPath.Error(vecPath, $"{name} の要素が数値ではありません"); return false; }
        }
        result = new Vec3(n[0], n[1], n[2]);
        return true;
    }

    // 有限な float のみ受け付ける（オーバーフローで Infinity になる値も拒否）
    private static bool TryFloat(JsonElement el, out float value)
    {
        value = 0;
        if (el.ValueKind != JsonValueKind.Number || !el.TryGetSingle(out value)) return false;
        return float.IsFinite(value);
    }
}
