using System.Linq;
using System.Text.Json;

namespace SandBox.Core;

/// <summary>ブロック定義 JSON の読み込みと検証。</summary>
internal static class BlockJson
{
    private static readonly string[] Allowed = { "id", "opaque", "color", "behavior", "shape", "texture", "textures", "movable", "liquid", "name", "translucent", "unbreakable", "light", "collision", "collision_height", "climbable", "fall_multiplier", "random_tick" };
    private static readonly string[] Optional = { "opaque", "behavior", "shape", "texture", "textures", "movable", "liquid", "name", "translucent", "unbreakable", "light", "collision", "collision_height", "climbable", "fall_multiplier", "random_tick" };

    /// <summary>
    /// 成功なら定義を返す。失敗なら null を返し、理由を error に入れる。
    /// knownGroups は登録済みブロックの shape.group の集まり（when.neighbor_group の照合に使う）。
    /// </summary>
    public static BlockDefinition? Parse(string json, out string error, IReadOnlySet<string>? knownGroups = null, List<string>? notes = null)
    {
        error = "";
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) { error = "ルートがオブジェクトではありません"; return null; }
            if (JsonKeys.TryFindUnknown(root, Allowed, out var unknownKey))
            { error = $"未知のキーです: {unknownKey}（使えるキー: {string.Join(", ", Allowed)}）"; return null; }
            // 重複したキーは後勝ちで黙って片方が消えるので拒否する（Issue #161。ShapeJson と同じ扱い）
            if (JsonKeys.TryFindDuplicate(root, out var dupKey))
            { error = $"キーが重複しています: {dupKey}（1 つだけ書いてください）"; return null; }

            // 任意キーの null は省略と同じ扱いにして、警告を 1 件残す（Issue #60）
            foreach (var key in Optional) BehaviorJson.NoteIfNull(root, key, "", notes);

            if (!root.TryGetProperty("id", out var idEl) || idEl.ValueKind != JsonValueKind.String)
            { error = "id が無いか文字列ではありません"; return null; }
            var id = idEl.GetString();
            if (!NamespacedId.TryParse(id, out _)) { error = $"不正な ID です: {id}"; return null; }

            // liquid は既定で不透明にしない（opaque を省いた液体が固体として描かれないように）
            bool liquid = false;
            if (root.TryGetProperty("liquid", out var lqEl) && lqEl.ValueKind != JsonValueKind.Null)
            {
                if (lqEl.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                { error = "liquid が真偽値ではありません"; return null; }
                liquid = lqEl.GetBoolean();
            }

            bool opaque = !liquid;
            if (root.TryGetProperty("opaque", out var opEl) && opEl.ValueKind != JsonValueKind.Null)
            {
                if (opEl.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                { error = "opaque が真偽値ではありません"; return null; }
                opaque = opEl.GetBoolean();
                if (liquid && opaque) { error = "liquid と opaque: true は同時に指定できません"; return null; }
            }

            if (!root.TryGetProperty("color", out var colEl) || colEl.ValueKind != JsonValueKind.Array)
            { error = "color が無いか配列ではありません"; return null; }
            if (colEl.GetArrayLength() != 3) { error = "color は 3 要素である必要があります"; return null; }
            var c = new byte[3];
            int i = 0;
            foreach (var e in colEl.EnumerateArray())
            {
                if (e.ValueKind != JsonValueKind.Number || !e.TryGetInt32(out var v) || v < 0 || v > 255)
                { error = "color の要素は 0〜255 の整数である必要があります"; return null; }
                c[i++] = (byte)v;
            }

            string? behavior = null;
            if (root.TryGetProperty("behavior", out var bhEl) && bhEl.ValueKind != JsonValueKind.Null)
            {
                if (bhEl.ValueKind != JsonValueKind.String) { error = "behavior が文字列ではありません"; return null; }
                behavior = bhEl.GetString();
                if (!NamespacedId.TryParse(behavior, out _)) { error = $"不正な behavior ID です: {behavior}"; return null; }
            }

            BlockShape? shape = null;
            if (root.TryGetProperty("shape", out var shEl) && shEl.ValueKind != JsonValueKind.Null)
            {
                if (liquid) { error = "liquid と shape は同時に指定できません"; return null; }
                shape = ShapeJson.Parse(shEl, out error, knownGroups, notes);
                if (shape is null) return null;
            }
            string? texture = null;
            if (root.TryGetProperty("texture", out var txEl) && txEl.ValueKind != JsonValueKind.Null)
            {
                if (txEl.ValueKind != JsonValueKind.String) { error = "texture が文字列ではありません"; return null; }
                texture = txEl.GetString();
            }
            BlockFaceTextures? faces = null;
            if (root.TryGetProperty("textures", out var tsEl) && tsEl.ValueKind != JsonValueKind.Null)
            {
                if (tsEl.ValueKind != JsonValueKind.Object) { error = "textures がオブジェクトではありません"; return null; }
                if (liquid) { error = "liquid と textures は同時に指定できません"; return null; }
                if (JsonKeys.TryFindUnknown(tsEl, new[] { "top", "side", "bottom" }, out var unknownFace))
                { error = $"未知のキーです: {unknownFace}"; return null; }
                // textures の重複キーも読み込みを止めず、後の値を使うことを警告する（トップレベルと同じ扱い）
                if (JsonKeys.TryFindDuplicate(tsEl, out var dupFace))
                    notes?.Add($"キーが重複しています: textures.{dupFace}（後の値を使います）");
                string?[] values = { null, null, null };
                string[] faceNames = { "top", "side", "bottom" };
                for (int f = 0; f < faceNames.Length; f++)
                {
                    BehaviorJson.NoteIfNull(tsEl, faceNames[f], "textures", notes);
                    if (!tsEl.TryGetProperty(faceNames[f], out var fEl) || fEl.ValueKind == JsonValueKind.Null) continue;
                    if (fEl.ValueKind != JsonValueKind.String) { error = $"textures の {faceNames[f]} が文字列ではありません"; return null; }
                    values[f] = fEl.GetString();
                }
                if (values.All(v => v is null))
                { error = "textures には少なくとも 1 つの面を文字列で指定してください"; return null; }
                faces = new BlockFaceTextures(values[0], values[1], values[2]);
            }
            bool movable = true;
            if (root.TryGetProperty("movable", out var mvEl) && mvEl.ValueKind != JsonValueKind.Null)
            {
                if (mvEl.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                { error = "movable が真偽値ではありません"; return null; }
                movable = mvEl.GetBoolean();
            }
            bool? translucent = null;
            if (root.TryGetProperty("translucent", out var tlEl) && tlEl.ValueKind != JsonValueKind.Null)
            {
                if (tlEl.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                { error = "translucent が真偽値ではありません"; return null; }
                translucent = tlEl.GetBoolean();
            }
            // 壊せない（unbreakable）は任意。既定は偽。真なら World.SetBlock が空気にする操作を拒否する（Issue #68）。
            bool unbreakable = false;
            if (root.TryGetProperty("unbreakable", out var ubEl) && ubEl.ValueKind != JsonValueKind.Null)
            {
                if (ubEl.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                { error = "unbreakable が真偽値ではありません"; return null; }
                unbreakable = ubEl.GetBoolean();
            }
            // 光の強さ（light）は任意。既定は 0（光らない）。0〜15 の整数（Issue #70）。
            int light = 0;
            if (root.TryGetProperty("light", out var liEl) && liEl.ValueKind != JsonValueKind.Null)
            {
                if (liEl.ValueKind != JsonValueKind.Number || !liEl.TryGetInt32(out light) || light < 0 || light > BlockLight.Max)
                { error = "light は 0〜15 の整数である必要があります"; return null; }
            }
            // 当たり判定（collision）は任意。既定は真。偽なら体がすり抜ける（たいまつ・作物など、Issue #283）。
            bool collides = true;
            if (root.TryGetProperty("collision", out var cnEl) && cnEl.ValueKind != JsonValueKind.Null)
            {
                if (cnEl.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                { error = "collision が真偽値ではありません"; return null; }
                collides = cnEl.GetBoolean();
            }
            // 当たり判定の高さ（collision_height）は任意。指定すると、形の各部分を下端 0 からこの高さまでの柱にする（柵は 1.5）。
            float collisionHeight = 0f;
            if (root.TryGetProperty("collision_height", out var chEl) && chEl.ValueKind != JsonValueKind.Null)
            {
                if (chEl.ValueKind != JsonValueKind.Number || !chEl.TryGetSingle(out collisionHeight) || !(collisionHeight > 0f && collisionHeight <= 2f))
                { error = "collision_height は 0 より大きく 2 以下の数である必要があります"; return null; }
            }
            // はしごのように上り下りできる（climbable）は任意。既定は偽。
            bool climbable = false;
            if (root.TryGetProperty("climbable", out var clEl) && clEl.ValueKind != JsonValueKind.Null)
            {
                if (clEl.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                { error = "climbable が真偽値ではありません"; return null; }
                climbable = clEl.GetBoolean();
            }
            // 落下の係数（fall_multiplier）は任意。既定 1。0 以上 10 以下の数（0 は落下ダメージを無くす。#467）。
            double fallMultiplier = 1.0;
            if (root.TryGetProperty("fall_multiplier", out var fmEl) && fmEl.ValueKind != JsonValueKind.Null)
            {
                if (fmEl.ValueKind != JsonValueKind.Number || !fmEl.TryGetDouble(out fallMultiplier) || !(fallMultiplier >= 0 && fallMultiplier <= 10))
                { error = "fall_multiplier は 0 以上 10 以下の数である必要があります"; return null; }
            }
            // ランダムティックの規則（random_tick）は任意（#475, #350）。
            IReadOnlyList<RandomTickRule>? randomTick = null;
            if (root.TryGetProperty("random_tick", out var rtEl) && rtEl.ValueKind != JsonValueKind.Null)
            {
                randomTick = RandomTickJson.Parse(rtEl, out error);
                if (randomTick is null) return null;
            }
            // 表示名（name）は任意。無ければ null（画面では ID を出す）。文字列以外は拒否する。
            string? displayName = null;
            if (root.TryGetProperty("name", out var nameEl) && nameEl.ValueKind != JsonValueKind.Null)
            {
                if (nameEl.ValueKind != JsonValueKind.String)
                { error = "name が文字列ではありません"; return null; }
                displayName = nameEl.GetString();
            }
            return new BlockDefinition(id!, opaque, new Color32(c[0], c[1], c[2]), behavior, shape, texture, movable, liquid, faces, displayName, translucent, unbreakable, light, collides, collisionHeight, climbable, fallMultiplier, randomTick);
        }
        // GetString は不正なサロゲートで InvalidOperationException を投げる
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            error = "JSON 不正: " + ex.Message;
            return null;
        }
    }
}
