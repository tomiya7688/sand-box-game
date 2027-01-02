using System.Text.Json;

namespace SandBox.Core;

/// <summary>容器の中身（chests.json）の読み込み・保存。形式は {"version":1,"containers":[{"x","y","z","items":{名前:個数}}]}。</summary>
public static class ContainerFile
{
    /// <summary>ファイル名（world フォルダの直下）。</summary>
    public const string FileName = "chests.json";

    /// <summary>形式の版。読み込み時に一致しなければ破損扱いにする。</summary>
    public const int FormatVersion = 1;

    /// <summary>読み込みの結果。Unreadable なら IO で読めなかった（上書きしてはならない）。Corrupt なら退避して空で始めた。</summary>
    public sealed record LoadResult(ContainerStore Store, bool Unreadable, string? Warning);

    /// <summary>
    /// path を読む。無ければ空の中身。IO で読めなければ Unreadable（ファイルには触れない）。
    /// 形式が不正なら、path を退避名へ移して空で始め、Warning に退避先を書く（中身は退避ファイルに残る）。
    /// </summary>
    public static LoadResult Load(string path, DateTime? now = null)
    {
        if (!File.Exists(path)) return new LoadResult(new ContainerStore(), false, null);
        byte[] bytes;
        try { bytes = File.ReadAllBytes(path); }
        catch (IOException) { return new LoadResult(new ContainerStore(), true, $"{FileName} を読めなかったため、中身は空で扱い、ファイルは変更しない"); }
        catch (UnauthorizedAccessException) { return new LoadResult(new ContainerStore(), true, $"{FileName} を読めなかったため、中身は空で扱い、ファイルは変更しない"); }

        var store = Parse(bytes, out var error);
        if (store is not null) return new LoadResult(store, false, null);
        var moved = CorruptFileBackup.TryMove(path, now ?? DateTime.Now);
        var where = moved is null ? "退避に失敗したため、ファイルは残したまま中身は空で扱う（保存は行わない）" : $"退避先: {moved}";
        return new LoadResult(new ContainerStore(), moved is null, $"{FileName} が不正（{error}）。{where}");
    }

    /// <summary>
    /// このセッションで中身を書いてよいか。中身を読めなかったとき（Unreadable）と、world.json を読めなかったときは書かない。
    /// 書くと、読めなかった側の元のデータを上書きするため。
    /// </summary>
    public static bool WritableWith(LoadResult result, WorldInfoLoadStatus worldStatus) =>
        !result.Unreadable && WorldInfoStore.MayWriteAfterLoad(worldStatus);

    /// <summary>中身を書く。位置の順は Y・Z・X で決まるので、同じ中身なら同じバイト列になる。</summary>
    public static byte[] Serialize(ContainerStore store)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = true }))
        {
            w.WriteStartObject();
            w.WriteNumber("version", FormatVersion);
            w.WriteStartArray("containers");
            foreach (var (pos, items) in store.All())
            {
                w.WriteStartObject();
                w.WriteNumber("x", pos.X);
                w.WriteNumber("y", pos.Y);
                w.WriteNumber("z", pos.Z);
                w.WriteStartObject("items");
                foreach (var name in items.Keys.OrderBy(k => k, StringComparer.Ordinal)) w.WriteNumber(name, items[name]);
                w.WriteEndObject();
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return ms.ToArray();
    }

    /// <summary>中身を path へ原子的に書く（DurableFile）。成功したら store の保存済みフラグを戻す。</summary>
    public static void Save(string path, ContainerStore store)
    {
        DurableFile.Replace(path, Serialize(store));
        store.MarkSaved();
    }

    /// <summary>
    /// バイト列を中身へ読む。形式・位置・個数・ID のどれかが不正なら null と理由を返す。
    /// 個数 0 の項目は無いものとして扱い、中身が空の位置は記録しない。
    /// </summary>
    public static ContainerStore? Parse(byte[] bytes, out string? error)
    {
        error = null;
        try
        {
            using var doc = JsonDocument.Parse(bytes);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) { error = "ルートがオブジェクトではありません"; return null; }
            if (!root.TryGetProperty("version", out var ver) || !ver.TryGetInt32(out var v) || v != FormatVersion)
            { error = "version が対応していません"; return null; }
            if (!root.TryGetProperty("containers", out var list) || list.ValueKind != JsonValueKind.Array)
            { error = "containers が配列ではありません"; return null; }

            var store = new ContainerStore();
            var seen = new HashSet<WorldPos>();
            foreach (var entry in list.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object) { error = "containers の要素がオブジェクトではありません"; return null; }
                if (!entry.TryGetProperty("x", out var xe) || !xe.TryGetInt32(out var x)
                    || !entry.TryGetProperty("y", out var ye) || !ye.TryGetInt32(out var y)
                    || !entry.TryGetProperty("z", out var ze) || !ze.TryGetInt32(out var z))
                { error = "位置 x・y・z が整数ではありません"; return null; }
                if (y < 0 || y >= Chunk.Height) { error = $"Y が範囲外です: {y}"; return null; }
                var pos = new WorldPos(x, y, z);
                if (!seen.Add(pos)) { error = $"同じ位置が重複しています: {x},{y},{z}"; return null; }
                if (!entry.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Object)
                { error = "items がオブジェクトではありません"; return null; }

                foreach (var prop in items.EnumerateObject())
                {
                    var name = prop.Name;
                    if (!NamespacedId.TryParse(name, out _)) { error = $"アイテム名が不正です: {name}"; return null; }
                    if (!prop.Value.TryGetInt32(out var n) || n < 0 || n > EffectLimits.MaxItemCount)
                    { error = $"個数が範囲外です: {name}"; return null; }
                    if (n == 0) continue;
                    // 同じ位置に入れる（TryDeposit は容量を見るので、読み込みでは直接の検査を済ませた値だけ足す）
                    if (!store.TryDeposit(pos, name, n, int.MaxValue)) { error = $"個数を読めません: {name}"; return null; }
                }
            }
            return store;
        }
        catch (JsonException e) { error = "JSON 不正: " + e.Message; return null; }
        catch (InvalidOperationException e) { error = "JSON 不正: " + e.Message; return null; }
    }
}
