using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace SandBox.Core;

/// <summary>world.json の読込結果の種類。</summary>
public enum WorldInfoLoadStatus
{
    /// <summary>ファイルが無い（新規ワールド）。</summary>
    Missing,
    /// <summary>正常に読み込めた。</summary>
    Ok,
    /// <summary>ファイルはあるが、読めない・壊れている。</summary>
    Unreadable,
}

/// <summary>
/// world.json の読込結果。Info は Status が Ok のときだけ非 null。
/// BackupPath は Unreadable のとき、元のファイルを退避した先（以前の起動で退避したものを含む。退避していない場合は null）。
/// Error は Unreadable の理由（ログ用）。
/// </summary>
public sealed record WorldInfoLoadResult(
    WorldInfoLoadStatus Status, WorldInfo? Info, string? BackupPath = null, string? Error = null)
{
    /// <summary>
    /// 読込時の警告（ログ用）。Missing のときは既定値で続行することを 1 件返す。他の状態では空。
    /// </summary>
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();

    /// <summary>
    /// このセッションで world.json を書いてよいか。読めなかった（Unreadable）場合は、退避できた後でも false。
    /// 書き直すと既定の Seed で元の値を上書きし、元の Seed は退避ファイルにしか残らなくなる（#160）。
    /// </summary>
    public bool MayWriteWorldInfo => WorldInfoStore.MayWriteAfterLoad(Status);

    /// <summary>
    /// チャンクの保存を止める理由と直し方（画面に出す 3 行の文）。止めないなら null。
    /// Unreadable のときは、チャンクのファイルの有無にかかわらず必ず入る。別の地形で上書きしないため（#396、設計 §5.1）。
    /// </summary>
    public string? ChunkSaveRefusedReason { get; init; }
}

/// <summary>
/// world.json の保存結果。Ok が false のとき Error に理由を入れる（成功時は空文字）。
/// 値が保存できない（NaN や無限大を含む）場合は例外を投げず、このレコードで失敗を返す。元のファイルには触れない。
/// </summary>
public sealed record WorldInfoSaveResult(bool Ok, string Error);

/// <summary>WorldInfo を JSON ファイルとして保存・読込する。</summary>
public static class WorldInfoStore
{
    /// <summary>
    /// 一時ファイル経由で原子的に保存する。PlayerX/Y/Z が有限でなければ、何も書かずに失敗を返す。
    /// 既存のファイルにある未知のキーは残す。残せない（既存のファイルを読み取れない）場合は、書かずに失敗を返す（#405）。
    /// 入出力の失敗は従来どおり例外を投げる（元のファイルには触れない）。
    /// </summary>
    public static WorldInfoSaveResult Save(string path, WorldInfo info)
    {
        if (!double.IsFinite(info.PlayerX) || !double.IsFinite(info.PlayerY) || !double.IsFinite(info.PlayerZ))
        {
            return new WorldInfoSaveResult(false, "プレイヤー位置が有限の値でないため、world.json を保存しない。");
        }

        // 読込と同じ範囲検査。範囲外を書くと、次回の Load で破損扱いになり退避されてしまうので、書かずに失敗を返す
        var invalid = FindInvalidValue(info);
        if (invalid != null)
        {
            return new WorldInfoSaveResult(false, $"範囲外の値のため world.json を保存しない。（{invalid}）");
        }
        // 一部だけの地点は、次回の Load で拒否されるので書かずに失敗を返す（#481）
        if (FindPartialSpawn(info) is { } partialSave)
        {
            return new WorldInfoSaveResult(false, $"リスポーン地点が一部だけのため world.json を保存しない。（{partialSave}）");
        }

        // 対になっていないサロゲートは JSON に書くと黙って U+FFFD になるので、書かずに失敗を返す
        if (HasUnpairedSurrogate(info.GeneratorFingerprint)
            || (info.GeneratorRawJson == null && HasUnpairedSurrogate(info.Generator))
            || info.Inventory?.Keys.Any(HasUnpairedSurrogate) == true)
        {
            return new WorldInfoSaveResult(false, "対になっていないサロゲートを含む文字列があるため、world.json を保存しない。");
        }

        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = path + ".tmp";
        try
        {
            var json = SerializeFile(info);
            if (File.Exists(path))
            {
                string existing;
                try { existing = ReadStrictUtf8(path); }
                // 不正な UTF-8 を U+FFFD に置き換えて書き戻すと、元のバイト列が黙って失われる。書かずに失敗を返す
                catch (DecoderFallbackException)
                {
                    return new WorldInfoSaveResult(false, "既存の world.json に UTF-8 として不正なバイトがあるため保存しない。ファイルを修正する。");
                }
                // Load と同じく、ルートや入れ子に同じキーが 2 つあるファイルは読めないものとして扱い、上書きしない（Issue #102）。
                // 壊れた JSON は FindDuplicateKey では判定できないので、下の KeepUnknownKeys が従来どおり拒否する
                string? duplicate;
                try { duplicate = FindDuplicateKey(existing); }
                catch (JsonException) { duplicate = null; }
                if (duplicate != null)
                    return new WorldInfoSaveResult(false, $"既存の world.json のキー {duplicate} が重複している。上書きしない（元のファイルには触れない）。");
                var merged = KeepUnknownKeys(existing, json, info);
                if (merged == null)
                    return new WorldInfoSaveResult(false, "既存のファイルの未知のキーを残せないため world.json を保存しない。ファイルを修正する。");
                json = merged;
            }
            // 移動の前に、一時ファイルの内容をディスクまで書き切る（電源断でも world.json が空や途中にならないように）
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(json);
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            File.Move(tmp, path, overwrite: true);
        }
        // 読んだ "Generator" の中の孤立サロゲートは書き直せず JsonException になる。定期保存でゲームを落とさず、失敗を返す（#378）
        catch (JsonException e)
        {
            return new WorldInfoSaveResult(false, $"JSON に書けない値があるため world.json を保存しない。（{e.Message}）");
        }
        catch
        {
            try { File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
        return new WorldInfoSaveResult(true, "");
    }

    private static bool HasUnpairedSurrogate(string? s)
    {
        if (s == null) return false;
        for (int i = 0; i < s.Length; i++)
        {
            if (!char.IsSurrogate(s[i])) continue;
            if (!char.IsHighSurrogate(s[i]) || i + 1 >= s.Length || !char.IsLowSurrogate(s[i + 1])) return true;
            i++;
        }
        return false;
    }

    /// <summary>
    /// existing のルートにある未知のキーを、値の原文のまま json に足して返す。
    /// existing が JSON オブジェクトでない、または読めないキー名（孤立サロゲート）がある場合は null。
    /// 既知の任意項目（Inventory / GeneratorFingerprint / Health / Hunger / SpawnX・Y・Z）は、info で null のときだけ既存の値を残す（#442）。
    /// </summary>
    private static string? KeepUnknownKeys(string existing, string json, WorldInfo info)
    {
        try
        {
            using var old = JsonDocument.Parse(existing);
            if (old.RootElement.ValueKind != JsonValueKind.Object) return null;
            var known = typeof(WorldInfoFile).GetProperties().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
            var nullOptional = new HashSet<string>(StringComparer.Ordinal);
            if (info.Inventory == null) nullOptional.Add(nameof(WorldInfo.Inventory));
            if (info.GeneratorFingerprint == null) nullOptional.Add(nameof(WorldInfo.GeneratorFingerprint));
            if (info.Health == null) nullOptional.Add(nameof(WorldInfo.Health));
            if (info.Hunger == null) nullOptional.Add(nameof(WorldInfo.Hunger));
            if (info.SpawnX == null) nullOptional.Add(nameof(WorldInfo.SpawnX));
            if (info.SpawnY == null) nullOptional.Add(nameof(WorldInfo.SpawnY));
            if (info.SpawnZ == null) nullOptional.Add(nameof(WorldInfo.SpawnZ));
            if (info.RespawnCountdown == null) nullOptional.Add(nameof(WorldInfo.RespawnCountdown));
            using var current = JsonDocument.Parse(json);
            // 今回の保存で書く欄（登録された数値を含む）は、既存の同じキーより新しい値を使う
            var unknown = old.RootElement.EnumerateObject()
                .Where(p => (!known.Contains(p.Name) || nullOptional.Contains(p.Name)) && !current.RootElement.TryGetProperty(p.Name, out _)).ToList();
            if (unknown.Count == 0) return json;

            using var buffer = new MemoryStream();
            using (var writer = new Utf8JsonWriter(buffer))
            {
                writer.WriteStartObject();
                foreach (var p in current.RootElement.EnumerateObject().Concat(unknown))
                {
                    writer.WritePropertyName(p.Name);
                    writer.WriteRawValue(p.Value.GetRawText());
                }
                writer.WriteEndObject();
            }
            return Encoding.UTF8.GetString(buffer.ToArray());
        }
        catch (JsonException) { return null; }
        catch (InvalidOperationException) { return null; }
    }

    /// <summary>
    /// チャンク保存の結果を見てから world.json を書く（#167）。今回の保存で失敗したチャンク、
    /// 再試行を止めたまま残っているチャンク、または今回は保存せず次回へ持ち越したチャンク（#198）があれば書かず、前の world.json を残す。
    /// そうしないと world.json だけが新しい TickCount を持ち、保存できていないチャンクと食い違う。
    /// </summary>
    public static WorldInfoSaveResult SaveAfterChunks(string path, WorldInfo info, AutosaveResult chunks, int gaveUpCount)
    {
        if (chunks.Failed.Count > 0 || gaveUpCount > 0 || chunks.Pending > 0)
            return new WorldInfoSaveResult(false, "チャンクの保存が残っている（失敗・上限・保存停止）ため、world.json を書かない（前の world.json を残す）。");
        return Save(path, info);
    }

    /// <summary>
    /// 読込の結果で書いてよいかを決め、よければ <see cref="SaveAfterChunks"/> で world.json を書く（#160）。
    /// 書いてはいけない場合はファイルに触れず null を返す（失敗ではない）。Main の定期保存はこれだけを呼ぶ。
    /// </summary>
    public static WorldInfoSaveResult? SaveIfAllowed(string path, WorldInfoLoadStatus loadStatus, WorldInfo info, AutosaveResult chunks, int gaveUpCount)
    {
        if (!MayWriteAfterLoad(loadStatus)) return null;
        return SaveAfterChunks(path, info, chunks, gaveUpCount);
    }

    /// <summary>
    /// 読込の結果から、このセッションで world.json を書いてよいかを決める（#160）。
    /// 読めなかった（Unreadable）場合は、退避できた後でも書かない。書き直すと既定の Seed で元の値を上書きし、
    /// 元の Seed は退避ファイルにしか残らなくなる。
    /// </summary>
    public static bool MayWriteAfterLoad(WorldInfoLoadStatus status) => status != WorldInfoLoadStatus.Unreadable;

    /// <summary>
    /// world.json を読み込む。「無い」と「あるが読めない」を区別して返す。
    /// 内容が壊れている場合は元のファイルを <c>world.json.corrupt-yyyyMMddHHmmss</c> へ名前変更して退避する（削除はしない）。
    /// 入出力の一時的な失敗（IOException・UnauthorizedAccessException）は退避せず、BackupPath は null のまま Unreadable を返す。
    /// 例外は外へ投げない。now はテスト用で、省略時は現在のローカル時刻。
    /// </summary>
    public static WorldInfoLoadResult Load(string path, DateTime? now = null)
    {
        var result = LoadInfo(path, now);
        // world.json だけが無い場合も Missing にしない。新規作成すると既定の Seed になる（#396）
        if (result.Status == WorldInfoLoadStatus.Missing && HasChunkFiles(path))
            result = new WorldInfoLoadResult(WorldInfoLoadStatus.Unreadable, null, null, "world.json が無いが、チャンクのファイルがある。");
        if (result.Status != WorldInfoLoadStatus.Unreadable) return result;
        // チャンクのファイルが無くても止める。flat の地形を書くと、元の地形の記録と食い違う（設計 §5.1）
        return result with { ChunkSaveRefusedReason = RecoveryGuide(path, result.BackupPath) };
    }

    // 復旧待ちの案内（設計 §5.1）。何が起きたか・退避先・直し方を 1 行ずつ書く
    private static string RecoveryGuide(string path, string? backup)
    {
        var inPlace = backup == null && File.Exists(path);
        var state = backup != null || inPlace ? "読めない" : "無い";
        var where = backup != null ? $"壊れたファイルの退避先: {backup}"
            : inPlace ? $"壊れたファイルは退避していない。元の場所のまま: {path}"
            : "退避ファイルは見つからない。";
        var fix = backup != null ? $"退避ファイルを修正し、{path} に戻して"
            : inPlace ? "使用中や権限が原因なら読めるようにし、内容が壊れているならそのファイルを修正して"
            : $"元の world.json を {path} に戻して";
        return $"world.json が{state}ため、ワールド情報とチャンクの保存を止めている。このセッションの変更は保存されない。\n"
            + $"{where}\n"
            + $"直し方: ゲームを終了し、{fix}から起動し直す。";
    }

    // world.json と同じ場所にチャンクのファイルがあるか。調べられない場合は、上書きを避けるため「ある」とする
    private static bool HasChunkFiles(string path)
    {
        try
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
            // 壊れて退避したチャンクだけが残っていても、既存のワールドとみなす（設計 §5.1）
            return Directory.Exists(dir) && (Directory.EnumerateFiles(dir, "chunk_*.sbch").Any()
                || Directory.EnumerateFiles(dir, "chunk_*.sbch.corrupt-*").Any());
        }
        catch (IOException) { return true; }
        catch (UnauthorizedAccessException) { return true; }
    }

    private static WorldInfoLoadResult LoadInfo(string path, DateTime? now)
    {
        if (!File.Exists(path))
        {
            // 壊れた world.json の退避先が残っていれば「無い」とみなさない。作り直すと別の Seed になる（#160）
            var corrupt = FindCorruptBackup(path);
            if (corrupt != null)
            {
                return new WorldInfoLoadResult(WorldInfoLoadStatus.Unreadable, null, corrupt,
                    $"world.json が無く、壊れた world.json の退避ファイルが残っている: {corrupt}。新しく始めるなら、このファイルを手で削除する。");
            }
            return new WorldInfoLoadResult(WorldInfoLoadStatus.Missing, null)
            {
                Warnings = new[] { "world.json が無いため既定値（位置・tick は初期値）で新規作成する。直前の状態は復元しない。" },
            };
        }

        string error;
        try
        {
            string text;
            try { text = ReadStrictUtf8(path); }
            // 不正な UTF-8 を U+FFFD に置き換えると、値が黙って別の文字に変わる。値は使わず、ファイルにも触れない
            catch (DecoderFallbackException)
            {
                return new WorldInfoLoadResult(WorldInfoLoadStatus.Unreadable, null, null, "world.json に UTF-8 として不正なバイトがある。置き換えずに読まない。");
            }
            // 同じキーが重複していたら、後勝ちで Seed などを黙って変えず読めない扱いにする（Issue #102）。
            // 元のファイルには触れない（退避も上書きもしない）
            var duplicate = FindDuplicateKey(text);
            if (duplicate != null)
            {
                return new WorldInfoLoadResult(WorldInfoLoadStatus.Unreadable, null, null, $"world.json のキー {duplicate} が重複している。");
            }
            // ルート直下のキーに孤立サロゲートがあれば、名前を読めず以降の検査が例外になる。読めないものとして扱う（#433）
            if (HasUnreadableRootKey(text))
            {
                return new WorldInfoLoadResult(WorldInfoLoadStatus.Unreadable, null, null, "world.json のルート直下に、名前を読めないキー（孤立サロゲート）がある。");
            }
            // 必要な項目が欠けていたら、既定値（0）で埋めて Ok にせず読めない扱いにする
            var missing = FindMissingField(text);
            if (missing != null)
            {
                error = $"world.json に必要な項目 {missing} が無い。";
            }
            else
            {
                // Seed が数値のときは long に正規化する（1e3 → 1000）。整数でなければ、元の値を失わないよう
                // 元のファイルには触れず（退避も上書きもせず）読めないものとして扱う（Issue #148）
                var normalized = NormalizeInteger(text, "Seed", out var seedError);
                if (seedError != null)
                {
                    return new WorldInfoLoadResult(WorldInfoLoadStatus.Unreadable, null, null, seedError);
                }
                normalized = NormalizeInteger(normalized, "TickCount", out var tickError);
                if (tickError != null)
                {
                    return new WorldInfoLoadResult(WorldInfoLoadStatus.Unreadable, null, null, tickError);
                }
                var info = JsonSerializer.Deserialize<WorldInfo>(normalized);
                if (info != null)
                {
                    // リスポーン地点が一部だけ（SpawnX のみ など）なら、黙って無視せず読めないものとして扱う（#481）
                    if (FindPartialSpawn(info) is { } partialSpawn)
                    {
                        return new WorldInfoLoadResult(WorldInfoLoadStatus.Unreadable, null, null, $"world.json のリスポーン地点が一部だけ。（{partialSpawn}）");
                    }
                    // 値が範囲外（負の tick、極端な座標）なら、黙って受け入れず読めないものとして扱う
                    var invalid = FindInvalidValue(info);
                    if (invalid == null)
                    {
                        // 未知の生成器名は警告のみ。flat で起動するが、info（world.json の値）は変えない
                        var warnings = info.Generator is { } g && !WorldGeneratorNames.IsKnown(g)
                            ? new[] { $"world.json の Generator「{g}」は未知の生成器のため flat で起動する。world.json の値は書き換えない。" }
                            : Array.Empty<string>();
                        // 文字列でない Generator（数値など）は原文を持たせ、保存時に文字列へ変えない
                        info = info with { GeneratorRawJson = NonStringGeneratorRaw(text), OtherStats = ReadOtherStats(text) };
                        return new WorldInfoLoadResult(WorldInfoLoadStatus.Ok, info) { Warnings = warnings };
                    }
                    error = $"world.json の値が範囲外。（{invalid}）";
                }
                else
                {
                    // JSON の null リテラルは読めないものとして扱う
                    error = "world.json の内容が null だった。";
                }
            }
        }
        catch (JsonException e) { error = e.Message; }
        catch (IOException e)
        {
            // 一時的な読込失敗（ロック・権限など）は、ファイルが壊れたとは限らないので退避しない（#226）
            return new WorldInfoLoadResult(WorldInfoLoadStatus.Unreadable, null, null, e.Message);
        }
        catch (UnauthorizedAccessException e)
        {
            return new WorldInfoLoadResult(WorldInfoLoadStatus.Unreadable, null, null, e.Message);
        }

        return new WorldInfoLoadResult(WorldInfoLoadStatus.Unreadable, null, CorruptFileBackup.TryMove(path, now ?? DateTime.Now), error);
    }

    /// <summary>path の破損退避ファイル（<see cref="CorruptFileBackup"/>）があれば 1 件返す。調べられない場合は null。</summary>
    private static string? FindCorruptBackup(string path)
    {
        try
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
            // 名前は corrupt-yyyyMMddHHmmss（重複時は -n）。時刻の桁は固定なので序数で比べ、同じ秒なら n を数値で比べる（-10 は -2 より後）
            var prefix = Path.GetFileName(path) + ".corrupt-";
            return Directory.EnumerateFiles(dir, prefix + "*")
                .Select(f => (Full: f, Key: CorruptBackupKey(Path.GetFileName(f), prefix)))
                .OrderBy(x => x.Key.Stamp, StringComparer.Ordinal)
                .ThenBy(x => x.Key.Suffix)
                .ThenBy(x => x.Full, StringComparer.Ordinal)
                .Select(x => x.Full)
                .LastOrDefault();
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    /// <summary>
    /// 退避名（prefix + yyyyMMddHHmmss + 任意の "-n"）を時刻と n に分ける。-n の無いものは 1 として数える（CorruptFileBackup の書式に合わせる）。
    /// 数値として読めない接尾辞は 0 とし、番号付きの退避より古い扱いにする。
    /// </summary>
    private static (string Stamp, int Suffix) CorruptBackupKey(string name, string prefix)
    {
        var rest = name.Length > prefix.Length ? name[prefix.Length..] : string.Empty;
        var stamp = rest.Length > 14 ? rest[..14] : rest;
        var tail = rest.Length > 14 ? rest[14..] : string.Empty;
        if (tail.Length == 0) return (stamp, 1);
        if (tail[0] == '-' && int.TryParse(tail[1..], NumberStyles.None, CultureInfo.InvariantCulture, out var n)) return (stamp, n);
        return (stamp, 0);
    }

    /// <summary>座標の絶対値の上限。これを超える座標は読めないものとして扱う。</summary>
    private const double MaxAbsCoordinate = 30000000;

    /// <summary>
    /// SpawnX / SpawnY / SpawnZ が一部だけ書かれていれば、足りない項目を示す理由（ログ用）を返す。
    /// 3 つともそろっている、または 3 つとも無い（null）なら null。
    /// </summary>
    private static string? FindPartialSpawn(WorldInfo info)
    {
        var present = new[] { info.SpawnX is not null, info.SpawnY is not null, info.SpawnZ is not null };
        if (present.All(p => p) || present.All(p => !p)) return null;
        var missing = new[] { "SpawnX", "SpawnY", "SpawnZ" }.Where((_, i) => !present[i]);
        return "足りない項目: " + string.Join(", ", missing) + "。3 つそろえるか、3 つとも省いてください。";
    }

    /// <summary>
    /// 値の範囲が不正なら理由（ログ用）を返す。問題なければ null。
    /// 負の TickCount は読めない。座標の絶対値が <see cref="MaxAbsCoordinate"/> を超えたら読めない。
    /// </summary>
    private static string? FindInvalidValue(WorldInfo info)
    {
        if (info.TickCount < 0) return "TickCount が負の値。";
        if (info.Inventory != null && info.Inventory.Values.Any(n => n < 1)) return "Inventory の個数が 1 未満。";
        if (Math.Abs(info.PlayerX) > MaxAbsCoordinate
            || Math.Abs(info.PlayerY) > MaxAbsCoordinate
            || Math.Abs(info.PlayerZ) > MaxAbsCoordinate)
        {
            return "座標の絶対値が 30000000 を超える。";
        }
        // 途中まで書かれた地点（一部だけ）も、書かれている値は範囲を確かめる
        if (new[] { info.SpawnX, info.SpawnY, info.SpawnZ }.Any(v => v is { } c && Math.Abs((double)c) > MaxAbsCoordinate))
        {
            return "リスポーン地点の座標の絶対値が 30000000 を超える。";
        }
        return null;
    }

    /// <summary>
    /// <paramref name="field"/>（"Seed" / "TickCount"）が数値で、整数の値（指数表記や「2.0」のような整数値の小数を含む）なら、long として読める JSON に書き直して返す。
    /// 整数値でない・long の範囲外なら seedError に理由を入れ、JSON は元のまま返す。
    /// 数値でない場合や、すでに整数の書式なら、何もせず元の JSON を返す（型の不一致は後段の Deserialize に任せる）。
    /// </summary>
    private static string NormalizeInteger(string json, string field, out string? seedError)
    {
        seedError = null;
        string raw;
        using (var doc = JsonDocument.Parse(json))
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return json;
            if (!doc.RootElement.TryGetProperty(field, out var seed) || seed.ValueKind != JsonValueKind.Number) return json;
            if (seed.TryGetInt64(out _)) return json;
            raw = seed.GetRawText();
        }

        if (!TryParseExactLong(raw, out var value))
        {
            seedError = $"world.json の {field} が整数でない、または範囲外。（{raw}）";
            return json;
        }

        try
        {
            var root = JsonNode.Parse(json)!.AsObject();
            root[field] = value;
            return root.ToJsonString();
        }
        catch (InvalidOperationException)
        {
            // 他の項目（Generator など）の文字列に孤立サロゲートがあると、書き直しが例外になる（#407）。
            // Load は例外を投げず、元のファイルに触れないまま読めないものとして返す
            seedError = $"world.json の {field} を書き直せない。他の項目の文字列に孤立サロゲートがある。";
            return json;
        }
    }

    /// <summary>
    /// JSON の数値の原文を、丸めずに long として読む。整数でない、または long の範囲外なら false。
    /// double を通すと 2^53 超や -2^63 未満が黙って別の値になるので、桁の文字列のまま扱う。
    /// </summary>
    private static bool TryParseExactLong(string raw, out long value)
    {
        value = 0;
        var e = raw.IndexOfAny(new[] { 'e', 'E' });
        var mantissa = e < 0 ? raw : raw[..e];
        var sign = mantissa.StartsWith('-') ? "-" : "";
        mantissa = mantissa[sign.Length..];
        var dot = mantissa.IndexOf('.');
        var allDigits = mantissa.Replace(".", "").TrimStart('0');
        if (allDigits.Length == 0) return true; // 0、0.0、0e5 など
        var exponent = 0;
        if (e >= 0 && !int.TryParse(raw[(e + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exponent))
            return false;
        var digits = allDigits.TrimEnd('0');
        // 値 = digits * 10^scale
        long scale = (long)exponent - (dot < 0 ? 0 : mantissa.Length - dot - 1) + (allDigits.Length - digits.Length);
        if (scale < 0 || digits.Length + scale > 19) return false;
        return long.TryParse(sign + digits + new string('0', (int)scale),
            NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>WorldInfo の必須項目（<see cref="WorldInfo"/> の各プロパティ名）。</summary>
    private static readonly string[] RequiredFields = { "Seed", "PlayerX", "PlayerY", "PlayerZ", "TickCount" };

    /// <summary>
    /// ルートと入れ子のオブジェクトのどこかに同じキーが 2 つ以上あれば、そのキー名を返す。無ければ null（Issue #102、#406）。
    /// </summary>
    private static string? FindDuplicateKey(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return FindDuplicateKeyIn(doc.RootElement);
    }

    private static string? FindDuplicateKeyIn(JsonElement el)
    {
        if (el.ValueKind == JsonValueKind.Object)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in el.EnumerateObject())
            {
                string name;
                // 孤立サロゲートのキーは名前を読めず InvalidOperationException になる。そのキーだけ比較から外す（#406）
                try { name = p.Name; }
                catch (InvalidOperationException) { continue; }
                if (!seen.Add(name)) return name;
            }
            foreach (var p in el.EnumerateObject())
            {
                var nested = FindDuplicateKeyIn(p.Value);
                if (nested != null) return nested;
            }
        }
        else if (el.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in el.EnumerateArray())
            {
                var nested = FindDuplicateKeyIn(item);
                if (nested != null) return nested;
            }
        }
        return null;
    }

    /// <summary>
    /// ルート直下のキーに、名前を読めないもの（孤立サロゲート）があれば true（Issue #433）。
    /// 入れ子のキーは <see cref="FindDuplicateKeyIn"/> で飛ばすだけなので、ここでは見ない。
    /// </summary>
    /// <summary>
    /// UTF-8 として厳密に読む（不正なバイトは <see cref="DecoderFallbackException"/>）。
    /// File.ReadAllText と同じく先頭の BOM は外す。
    /// </summary>
    private static string ReadStrictUtf8(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true)
            .GetString(bytes, start, bytes.Length - start);
    }

    private static bool HasUnreadableRootKey(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object) return false;
        foreach (var p in doc.RootElement.EnumerateObject())
        {
            try { _ = p.Name; }
            catch (InvalidOperationException) { return true; }
        }
        return false;
    }

    /// <summary>
    /// JSON オブジェクトに無い必須項目の名前を返す。全部そろっていれば null。
    /// ルートがオブジェクトでなければ null を返し、型の不一致は後段の Deserialize に任せる。
    /// 比較は Deserialize と同じく大文字小文字を区別する（ordinal）。小文字のキーは欠損扱いになる。
    /// </summary>
    private static string? FindMissingField(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in doc.RootElement.EnumerateObject()) names.Add(p.Name);
        foreach (var f in RequiredFields)
        {
            if (!names.Contains(f)) return f;
        }
        return null;
    }

    /// <summary>
    /// "Generator" が文字列でないとき、その JSON 原文を返す（例: <c>123</c>）。文字列・無し・ルートがオブジェクトでなければ null。
    /// Deserialize と同じく大文字小文字を区別する。
    /// </summary>
    private static string? NonStringGeneratorRaw(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;
        if (!doc.RootElement.TryGetProperty("Generator", out var g) || g.ValueKind == JsonValueKind.String) return null;
        return g.GetRawText();
    }

    /// <summary>
    /// 保存する JSON の文字列。OtherStats（体力・空腹以外の登録された数値）は、ID をキーにしてルート直下に書く。
    /// 既知の欄と同じ名前の ID は書かない（既知の欄を優先する）。OtherStats が無ければ従来どおり。
    /// </summary>
    private static string SerializeFile(WorldInfo info)
    {
        if (info.OtherStats is not { Count: > 0 } other) return JsonSerializer.Serialize(ToFile(info));
        var node = JsonSerializer.SerializeToNode(ToFile(info))!.AsObject();
        foreach (var (id, value) in other.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            if (!node.ContainsKey(id)) node[id] = value;
        }
        return node.ToJsonString();
    }

    /// <summary>
    /// 読んだ JSON のルート直下にある、既知の欄以外の整数（登録された数値の候補）を ID → 値で返す。無ければ null。
    /// 体力と空腹の欄（Health / Hunger）は既知の欄なので含めない。
    /// </summary>
    private static IReadOnlyDictionary<string, int>? ReadOtherStats(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;
        var known = typeof(WorldInfoFile).GetProperties().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        var stats = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var p in doc.RootElement.EnumerateObject())
        {
            if (known.Contains(p.Name) || p.Value.ValueKind != JsonValueKind.Number || !p.Value.TryGetInt32(out var v)) continue;
            stats[p.Name] = v;
        }
        return stats.Count == 0 ? null : stats;
    }

    /// <summary>保存する形。Generator は元の JSON 値（文字列・数値など）をそのまま書く。</summary>
    private sealed record WorldInfoFile(long Seed, double PlayerX, double PlayerY, double PlayerZ, long TickCount,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JsonElement? Generator,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyDictionary<string, int>? Inventory,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? GeneratorFingerprint,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Health,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Hunger,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? SpawnX,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? SpawnY,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? SpawnZ,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? RespawnCountdown,
        int WorldTime);

    /// <summary>WorldInfo を保存する形に変える。原文があれば原文を、無ければ名前を文字列として書く。</summary>
    private static WorldInfoFile ToFile(WorldInfo info)
    {
        JsonElement? generator = null;
        if (info.GeneratorRawJson != null)
        {
            using var doc = JsonDocument.Parse(info.GeneratorRawJson);
            generator = doc.RootElement.Clone();
        }
        else if (info.Generator != null)
        {
            generator = JsonSerializer.SerializeToElement(info.Generator);
        }
        return new WorldInfoFile(info.Seed, info.PlayerX, info.PlayerY, info.PlayerZ, info.TickCount, generator, info.Inventory, info.GeneratorFingerprint, info.Health, info.Hunger, info.SpawnX, info.SpawnY, info.SpawnZ, info.RespawnCountdown, info.WorldTime);
    }
}
