using System.Security;

namespace SandBox.Core;

/// <summary>mods フォルダから JSON 定義を読み、レジストリへ登録する。不正な定義は警告して捨てる。</summary>
public class ModLoader
{
    private readonly BlockRegistry _blocks;
    private readonly ItemRegistry _items;
    private readonly LoadReport _report;

    public ModLoader(BlockRegistry blocks, ItemRegistry items, LoadReport report)
    {
        _blocks = blocks;
        _items = items;
        _report = report;
    }

    /// <summary>modsRoot 直下の各フォルダを mod として名前順に読む。</summary>
    public void LoadMods(string modsRoot)
    {
        string[] mods;
        try
        {
            if (!Directory.Exists(modsRoot)) { _report.Warn($"mods フォルダがありません: {modsRoot}"); return; }
            mods = Directory.GetDirectories(modsRoot);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or SecurityException)
        {
            _report.Warn($"mods フォルダを読めません: {modsRoot} ({ex.Message})");
            return;
        }
        Array.Sort(mods, StringComparer.Ordinal);

        // ブロックを先に全て読み、その後アイテムを読む（places_block の解決のため）
        foreach (var mod in mods) LoadBlocks(Path.Combine(mod, "blocks"));
        foreach (var mod in mods) LoadItems(Path.Combine(mod, "items"));
    }

    private void LoadBlocks(string dir)
    {
        foreach (var file in JsonFiles(dir))
        {
            var text = ReadFile(file);
            if (text is null) continue;
            BlockDefinition? def;
            string error;
            try { def = BlockJson.Parse(text, out error); }
            catch (Exception ex) { def = null; error = "想定外のエラー: " + ex.Message; }
            if (def is null) { _report.Warn($"{file}: {error}"); continue; }
            if (def.Name == "base:air") { _report.Warn($"{file}: base:air は自動登録済みのため無視します"); continue; }
            if (_blocks.TryIdOf(def.Name, out _)) { _report.Warn($"{file}: ブロック ID が重複しています: {def.Name}"); continue; }
            try { _blocks.Register(def); }
            catch (InvalidOperationException ex) { _report.Warn($"{file}: 登録できません: {ex.Message}"); }
        }
    }

    private void LoadItems(string dir)
    {
        foreach (var file in JsonFiles(dir))
        {
            var text = ReadFile(file);
            if (text is null) continue;
            ItemJson.Raw? raw;
            string error;
            try { raw = ItemJson.Parse(text, out error); }
            catch (Exception ex) { raw = null; error = "想定外のエラー: " + ex.Message; }
            if (raw is null) { _report.Warn($"{file}: {error}"); continue; }
            if (_items.TryIdOf(raw.Value.Id, out _)) { _report.Warn($"{file}: アイテム ID が重複しています: {raw.Value.Id}"); continue; }

            ushort? places = null;
            if (raw.Value.PlacesBlock is { } name)
            {
                if (!_blocks.TryIdOf(name, out var blockId))
                {
                    _report.Warn($"{file}: places_block が存在しないブロックを指しています: {name}");
                    continue;
                }
                places = blockId;
            }
            try { _items.Register(new ItemDefinition(raw.Value.Id, places)); }
            catch (InvalidOperationException ex) { _report.Warn($"{file}: 登録できません: {ex.Message}"); }
        }
    }

    // フォルダが無ければ空。ファイル名順。
    private IEnumerable<string> JsonFiles(string dir)
    {
        try
        {
            if (!Directory.Exists(dir)) return Array.Empty<string>();
            var files = Directory.GetFiles(dir, "*.json");
            Array.Sort(files, StringComparer.Ordinal);
            return files;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or SecurityException)
        {
            _report.Warn($"フォルダを読めません: {dir} ({ex.Message})");
            return Array.Empty<string>();
        }
    }

    private string? ReadFile(string file)
    {
        try { return File.ReadAllText(file); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or SecurityException)
        {
            _report.Warn($"{file}: 読込に失敗しました ({ex.Message})");
            return null;
        }
    }
}
