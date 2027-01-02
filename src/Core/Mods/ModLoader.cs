using System.Security;
using System.Text;
using System.Text.Json;

namespace SandBox.Core;

/// <summary>mods フォルダから JSON 定義を読み、レジストリへ登録する。不正な定義は警告して捨てる。</summary>
public class ModLoader
{
    private readonly BlockRegistry _blocks;
    private readonly ItemRegistry _items;
    private readonly LoadReport _report;
    private readonly BehaviorRegistry _behaviors;
    private readonly AnimationRegistry _animations;
    private readonly StructureLibrary _structures;
    private readonly BiomeRegistry _biomes;
    private readonly RecipeRegistry _recipes;
    private readonly Dictionary<string, string> _recipeFiles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _entityFiles = new(StringComparer.Ordinal);
    // 絵の名前（"art:" を除く）→ 採用した PNG のフルパス。読み込みで採用されたものだけ入る。
    private readonly Dictionary<string, string> _artTexturePaths = new();
    private readonly HashSet<string> _warnedDuplicateArt = new(StringComparer.Ordinal);
    // 行動定義の ID → 読んだファイルのパス（参照の警告の先頭に付けるため。全ファイルの読み込み後に検査するので必要）
    private readonly Dictionary<string, string> _behaviorFiles = new(StringComparer.Ordinal);
    // 登録に成功した ID → その定義を書いたファイルのパス（ID 重複の警告で、残した方のファイルを名指しするため）。
    private readonly Dictionary<string, string> _blockFiles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _itemFiles = new(StringComparer.Ordinal);
    // 数値の ID → 読んだファイルのパス（数値の警告の先頭に付けるため。全 mod の数値を読んでから検査する）
    private readonly Dictionary<string, string> _statFiles = new(StringComparer.Ordinal);
    // 登録に成功した形のあるブロック（ファイル名と定義）。全 mod の登録後に、腕の when.neighbor_group を検査する。
    private readonly List<(string File, BlockDefinition Def)> _shapedBlocks = new();
    // 登録に成功した behavior 付きのブロック（ファイル、ブロック名、行動定義名）。行動定義の作用が読み込みで捨てられた後に検査するため、名前だけ残す。
    private readonly List<(string File, string Block, string Behavior)> _blockBehaviors = new();

    public StructureLibrary Structures => _structures;

    /// <summary>読み込んだ数値（stat）の定義（mods/&lt;ns&gt;/stats）。</summary>
    public StatRegistry Stats { get; } = new();

    /// <summary>読み込んだバイオーム（mods/&lt;ns&gt;/biomes）。地形生成はまだ使わない。</summary>
    public BiomeRegistry Biomes => _biomes;
    /// <summary>読み込んだ worldgen 定義（mods/&lt;ns&gt;/worldgen）。terrain-1 が使う。</summary>
    public WorldGenRegistry WorldGen { get; } = new();
    /// <summary>読み込んだ鉱石定義（mods/&lt;ns&gt;/ores）。terrain-1 が使う。</summary>
    public OreRegistry Ores { get; } = new();
    /// <summary>読み込んだエンティティ定義。出現や移動はまだ行わない（読み込みと検証だけ）。</summary>
    public EntityRegistry Entities { get; } = new();

    /// <summary>絵の名前 → PNG のフルパス。Godot 側が atlas に読み込むために使う。</summary>
    public IReadOnlyDictionary<string, string> ArtTexturePaths => _artTexturePaths;

    public ModLoader(BlockRegistry blocks, ItemRegistry items, LoadReport report)
        : this(blocks, items, report, new BehaviorRegistry())
    {
    }

    public ModLoader(BlockRegistry blocks, ItemRegistry items, LoadReport report, BehaviorRegistry behaviors)
        : this(blocks, items, report, behaviors, new AnimationRegistry())
    {
    }

    public ModLoader(BlockRegistry blocks, ItemRegistry items, LoadReport report, BehaviorRegistry behaviors, AnimationRegistry animations)
        : this(blocks, items, report, behaviors, animations, new StructureLibrary())
    {
    }

    public ModLoader(BlockRegistry blocks, ItemRegistry items, LoadReport report, BehaviorRegistry behaviors, AnimationRegistry animations, StructureLibrary structures)
        : this(blocks, items, report, behaviors, animations, structures, new BiomeRegistry())
    {
    }

    public ModLoader(BlockRegistry blocks, ItemRegistry items, LoadReport report, BehaviorRegistry behaviors, AnimationRegistry animations, StructureLibrary structures, BiomeRegistry biomes, RecipeRegistry? recipes = null)
    {
        _recipes = recipes ?? new RecipeRegistry();
        _structures = structures;
        _biomes = biomes;
        _animations = animations;
        _blocks = blocks;
        _items = items;
        _report = report;
        _behaviors = behaviors;
    }

    /// <summary>modsRoot 直下の各フォルダを mod として名前順に読む。</summary>
    public void LoadMods(string modsRoot)
    {
        string[] mods;
        try
        {
            if (!Directory.Exists(modsRoot)) { _report.Warn($"mods フォルダがありません: {modsRoot}"); return; }
            mods = Directory.GetDirectories(modsRoot);
            if (mods.Length == 0) _report.Warn($"mods フォルダに mod がありません: {modsRoot}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or SecurityException)
        {
            _report.Warn($"mods フォルダを読めません: {modsRoot}（{ex.Message}）");
            return;
        }
        Array.Sort(mods, StringComparer.Ordinal);
        WarnIgnoredEntries(modsRoot, mods);

        // 数値は行動定義が参照するので先に読む
        foreach (var mod in mods) LoadStats(mod, Path.Combine(mod, "stats"));
        WarnUnknownStatReferences();
        // アニメーション、行動定義、ブロック、アイテムの順に読む（animation / behavior / places_block の解決のため）
        foreach (var mod in mods) LoadAnimations(mod, Path.Combine(mod, "animations"));
        foreach (var mod in mods) LoadBehaviors(mod, Path.Combine(mod, "behaviors"));
        ResolveBehaviorAnimations();
        // when.neighbor_group の照合用に、全 mod の shape.group を先に集める（後の mod で定義されたグループを参照できるように）
        var knownGroups = CollectShapeGroups(mods);
        knownGroups.UnionWith(_blocks.Groups);
        foreach (var mod in mods) LoadBlocks(mods, mod, Path.Combine(mod, "blocks"), knownGroups);
        WarnUnregisteredNeighborGroups();
        WarnUnregisteredRandomTickBlocks();
        ResolveBehaviorBlocks();
        WarnEffectFreeBehaviors();
        foreach (var mod in mods) LoadItems(mod, Path.Combine(mod, "items"));
        // has / take / give のアイテムは、全 mod のアイテムを読んでから解決する。無効にした遷移は到達判定でもたどらない
        ResolveBehaviorItems();
        ResolveInteractItems();
        // レシピは項目の後に読む（材料と完成品の項目を解決するため）
        foreach (var mod in mods) LoadRecipes(mod, Path.Combine(mod, "recipes"));
        WarnStationMismatches();
        WarnUnreachableStates();
        // バイオーム・worldgen・鉱石が参照するブロック名は、ブロックを全部読んだ後に照合する（LoadBiomes などの中で WarnMissingBlock）
        foreach (var mod in mods) LoadBiomes(mod, Path.Combine(mod, "biomes"));
        foreach (var mod in mods) LoadWorldGen(mod, Path.Combine(mod, "worldgen"));
        foreach (var mod in mods) LoadOres(mod, Path.Combine(mod, "ores"));
        foreach (var mod in mods) LoadEntities(mod, Path.Combine(mod, "entities"));
        // 構造物は全 mod のブロックが登録された後に読む（パレットのブロック名を解決するため）
        foreach (var mod in mods) LoadStructures(mod, Path.Combine(mod, "structures"));
    }

    // 読み込まれるフォルダ（mod フォルダ直下）。これ以外のフォルダは読まれないので、警告する（#203）。
    private static readonly string[] KnownModFolders =
    {
        "animations", "behaviors", "biomes", "blocks", "entities", "items", "ores", "recipes", "stats", "structures", "textures", "worldgen",
    };

    // 読まれないものを黙って捨てないよう警告する（#203）: mods 直下の JSON、mod フォルダ直下の JSON、知らないフォルダ（綴り違いなど）。
    // 隠しフォルダ・隠しファイルは従来どおり警告しない。
    private void WarnIgnoredEntries(string modsRoot, string[] mods)
    {
        foreach (var file in JsonFiles(modsRoot))
            _report.Warn($"{file}: mods 直下の JSON は読み込まれません（mod のフォルダの中の blocks などに置いてください）");
        foreach (var mod in mods)
        {
            foreach (var file in JsonFiles(mod))
                _report.Warn($"{file}: mod フォルダ直下の JSON は読み込まれません（blocks などのフォルダに置いてください）");
            string[] subs;
            try { subs = Directory.GetDirectories(mod); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or SecurityException)
            {
                _report.Warn($"フォルダを読めません: {mod}（{ex.Message}）");
                continue;
            }
            foreach (var sub in subs)
            {
                var name = Path.GetFileName(sub);
                if (name.StartsWith('.') || Array.IndexOf(KnownModFolders, name) >= 0) continue;
                _report.Warn($"{sub}: 不明なフォルダは読み込まれません（綴りを確認してください。読むフォルダ: {string.Join("、", KnownModFolders)}）");
            }
        }
    }

    // mods/<ns>/stats/*.json。ID は JSON の id。同じ ID は先に読んだ定義が残る。
    private void LoadStats(string modDir, string dir)
    {
        foreach (var file in JsonFiles(dir))
        {
            var text = ReadFile(file);
            if (text is null) continue;
            var def = StatJson.Parse(text, out var error);
            if (def is null) { _report.Warn($"{file}: {error}"); continue; }
            WarnIfNamespaceDiffers(file, modDir, def.Id);
            var localName = def.Id.Substring(def.Id.IndexOf(':') + 1);
            var shadowed = Stats.TryResolve(localName, out var first) && first.Id != def.Id ? first.Id : null;
            try { Stats.Register(def); _statFiles[def.Id] = file; }
            catch (InvalidOperationException ex) { _report.Warn($"{file}: 登録できません: {ex.Message}"); continue; }
            if (shadowed is not null)
                _report.Warn($"{file}: 短い名前 {localName} は先に読んだ {shadowed} を指します（{def.Id} は ID で指定してください）");
        }
    }

    // change の when が存在しない数値を指していたら、その change だけを捨てる（全 mod の数値を読んでから確かめる）
    private void WarnUnknownStatReferences()
    {
        foreach (var def in Stats.All)
        {
            var kept = new List<StatChange>();
            foreach (var change in def.Change)
            {
                var unknown = change.When is null
                    ? new List<string>()
                    : ConditionStats(change.When).Where(id => !Stats.TryResolve(id, out _)).Distinct().ToList();
                if (unknown.Count == 0) kept.Add(change);
                else _report.Warn($"{(_statFiles.TryGetValue(def.Id, out var statFile) ? statFile + ": " : "")}数値 {def.Id}: change の when が存在しない数値を指すため捨てます: {string.Join("、", unknown)}");
            }
            if (kept.Count != def.Change.Count) Stats.Replace(def with { Change = kept });
        }
    }

    private static IEnumerable<string> ConditionStats(Condition c) => c switch
    {
        StatCondition s => new[] { s.Stat },
        AllCondition all => all.Items.SelectMany(ConditionStats),
        AnyCondition any => any.Items.SelectMany(ConditionStats),
        NotCondition not => ConditionStats(not.Inner),
        _ => Enumerable.Empty<string>(),
    };

    // mods/<ns>/biomes/<stem>.json → "<ns>:<stem>"。ID はファイル名から作るので、名前空間は mod フォルダ名と必ず一致する。
    private void LoadBiomes(string modDir, string dir)
    {
        var modName = Path.GetFileName(modDir);
        if (!IsValidNamespace(modName))
        {
            foreach (var file in JsonFiles(dir))
                _report.Warn($"{file}: mod フォルダ名 '{modName}' が不正（英小文字・数字・_ のみ）なのでバイオームを読み飛ばします");
            return;
        }
        foreach (var file in JsonFiles(dir))
        {
            var id = modName + ":" + Path.GetFileNameWithoutExtension(file);
            if (!NamespacedId.TryParse(id, out _))
            {
                _report.Warn($"{file}: バイオームの名前が不正なので読み飛ばします: {id}");
                continue;
            }
            var text = ReadFile(file);
            if (text is null) continue;
            BiomeDefinition? def;
            string error;
            var notes = new List<string>();
            try { def = BiomeJson.Parse(text, id, out error, notes); }
            catch (Exception ex) { def = null; error = "想定外のエラー: " + ex.Message; }
            foreach (var n in notes) _report.Warn($"{file}: {n}");
            if (def is null) { _report.Warn($"{file}: {error}"); continue; }
            WarnMissingBlock(file, "バイオーム " + def.Id, def.Top);
            WarnMissingBlock(file, "バイオーム " + def.Id, def.Filler);
            foreach (var plant in def.Plants) WarnMissingBlock(file, "バイオーム " + def.Id + " の plants", plant);
            try { _biomes.Register(def); }
            catch (InvalidOperationException ex) { _report.Warn($"{file}: 登録できません: {ex.Message}"); }
        }
    }

    // mods/<ns>/worldgen/<stem>.json → "<ns>:<stem>"（LoadBiomes と同じ扱い）
    private void LoadWorldGen(string modDir, string dir)
    {
        LoadDefinitions(modDir, dir, "worldgen", WorldGenJson.Parse, WorldGen.Register, (def, file) =>
        {
            WarnMissingBlock(file, "worldgen " + def.Id, def.Stone);
            WarnMissingBlock(file, "worldgen " + def.Id, def.Water);
            WarnMissingBlock(file, "worldgen " + def.Id, def.WaterBed);
        });
    }

    // mods/<ns>/ores/<stem>.json → "<ns>:<stem>"。ブロックの存在は読み込み時に照合する（WarnMissingBlock）
    private void LoadOres(string modDir, string dir)
    {
        LoadDefinitions(modDir, dir, "鉱石", OreJson.Parse, Ores.Register, (def, file) => WarnMissingBlock(file, "鉱石 " + def.Id, def.Block));
    }

    // 地形生成が使うブロック名（鉱石・worldgen・バイオーム）が登録されていなければ警告にする。
    // 地形生成は、欠けた鉱石を置かず、欠けた石・水・地表は例外で止まる。読み込み時に分かるよう、ここで検査する。
    private void WarnMissingBlock(string file, string owner, string blockName)
    {
        if (!_blocks.TryIdOf(blockName, out _))
            _report.Warn($"{file}: {owner} が存在しないブロック {blockName} を指しています");
    }

    private delegate T? DefinitionParser<T>(string json, string id, out string error, List<string> notes) where T : class;

    private void LoadDefinitions<T>(string modDir, string dir, string kind, DefinitionParser<T> parse, Action<T> register, Action<T, string>? check = null) where T : class
    {
        var modName = Path.GetFileName(modDir);
        if (!IsValidNamespace(modName))
        {
            foreach (var file in JsonFiles(dir))
                _report.Warn($"{file}: mod フォルダ名 '{modName}' が不正（英小文字・数字・_ のみ）なので{kind}を読み飛ばします");
            return;
        }
        foreach (var file in JsonFiles(dir))
        {
            var id = modName + ":" + Path.GetFileNameWithoutExtension(file);
            if (!NamespacedId.TryParse(id, out _))
            {
                _report.Warn($"{file}: {kind}の名前が不正なので読み飛ばします: {id}");
                continue;
            }
            var text = ReadFile(file);
            if (text is null) continue;
            T? def;
            string error;
            var notes = new List<string>();
            try { def = parse(text, id, out error, notes); }
            catch (Exception ex) { def = null; error = "想定外のエラー: " + ex.Message; }
            foreach (var n in notes) _report.Warn($"{file}: {n}");
            if (def is null) { _report.Warn($"{file}: {error}"); continue; }
            check?.Invoke(def, file);
            try { register(def); }
            catch (InvalidOperationException ex) { _report.Warn($"{file}: 登録できません: {ex.Message}"); }
        }
    }

    private void LoadStructures(string modDir, string dir)
    {
        var modName = Path.GetFileName(modDir);
        var modNameValid = IsValidNamespace(modName);
        foreach (var file in JsonFiles(dir))
        {
            var stem = Path.GetFileNameWithoutExtension(file);
            if (!StructureNames.IsValidName(stem))
            {
                _report.Warn($"{file}: 構造物の名前が不正なので読み飛ばします");
                continue;
            }
            if (!modNameValid)
            {
                _report.Warn($"{file}: mod フォルダ名 '{modName}' が不正（英小文字・数字・_ のみ）なので構造物を読み飛ばします");
                continue;
            }
            var id = modName + ":" + stem;
            // 読む前にサイズを判定する。大きすぎるファイルは全部読まない（#265）。
            if (StructureLimits.IsFileTooLarge(file, out var bytes))
            {
                _report.Warn($"{file}: 構造物のファイルが大きすぎるので読み飛ばします（{bytes} バイト。上限 {StructureLimits.MaxFileBytes} バイト）");
                continue;
            }
            var text = ReadFile(file);
            if (text is null) continue;
            StructureParseResult result;
            try { result = StructureTemplateJson.Parse(text, _blocks); }
            catch (Exception ex) { _report.Warn($"{file}: 想定外のエラー: {ex.Message}"); continue; }

            if (result.Kind == StructureParseKind.Unresolved && result.Error.Contains("不明なブロック"))
            {
                _report.Warn($"{file}: {result.Error}: テンプレート {id} を読み飛ばします");
                continue;
            }
            if (result.Kind != StructureParseKind.Ok || result.Template is null)
            {
                _report.Warn($"{file}: {result.Error}");
                continue;
            }
            foreach (var w in result.Warnings) _report.Warn($"{file}: {w}");
            var entry = new StructureEntry(id, string.IsNullOrEmpty(result.Template.Name) ? stem : result.Template.Name, result.Template, true);
            if (!_structures.AddMod(entry)) _report.Warn($"{file}: 識別名が重複しています: {id}");
        }
        WarnJsonInSubfolders(dir);
    }

    // サブフォルダの中の構造物は読まない（ID の作り方を決めていない）。黙って消えて見えないよう、JSON を含むサブフォルダごとに警告する（#112）。
    private void WarnJsonInSubfolders(string dir)
    {
        if (!Directory.Exists(dir)) return;
        IEnumerable<string> subs;
        try { subs = Directory.EnumerateDirectories(dir, "*", SearchOption.AllDirectories).ToList(); }
        catch (IOException) { return; }
        catch (UnauthorizedAccessException) { return; }
        foreach (var sub in subs)
        {
            if (JsonFiles(sub).Any())
                _report.Warn($"{sub}: サブフォルダの中の構造物は読みません。structures フォルダの直下に置いてください");
        }
    }

    // ID の名前空間（mod フォルダ名）の規則: 空でなく、英小文字・数字・_ だけ（NamespacedId と同じ）。
    private static bool IsValidNamespace(string name)
    {
        if (name.Length == 0) return false;
        foreach (var c in name)
        {
            if (!(c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_')) return false;
        }
        return true;
    }

    // ID の名前空間（"base:stone" の base）が mod フォルダ名と違うときは警告する。受け入れは変えない（既存の mod を壊さないため）。
    // フォルダ名が名前空間の規則に合わないときは、その旨を警告する（読み込みは止めない）。
    private void WarnIfNamespaceDiffers(string file, string modDir, string id)
    {
        var modName = Path.GetFileName(modDir);
        if (!IsValidNamespace(modName))
        {
            _report.Warn($"{file}: mod フォルダ名 '{modName}' が不正（英小文字・数字・_ のみ）: {id}");
            return;
        }
        var ns = id.Substring(0, id.IndexOf(':'));
        if (ns != modName) _report.Warn($"{file}: ID の名前空間 '{ns}' が mod フォルダ名 '{modName}' と違います: {id}");
    }

    // 登録済みの形のブロックについて、腕の when.neighbor_group が登録済みのグループに無ければ警告する。
    // 拒否されたブロックの group は knownGroups に入るが、ここで登録済みの集まりと照合するので、黙って一度も一致しない腕は残らない。
    private void WarnUnregisteredNeighborGroups()
    {
        // 向き付きの形（shape.facing: true）を持つ登録済みのグループ。when.facing は隣がこのグループに入るときだけ合う（ShapeResolver）
        var facingGroups = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (_, def) in _shapedBlocks)
            if (def.Shape!.HasFacing) facingGroups.Add(def.Shape.Group);
        foreach (var (file, def) in _shapedBlocks)
        {
            foreach (var arm in def.Shape!.Arms)
            {
                if (arm.When is not { } when) continue;
                if (!_blocks.Groups.Contains(when.NeighborGroup))
                {
                    _report.Warn($"{file}: when.neighbor_group に対応する登録済みブロックがありません（グループ {when.NeighborGroup} のブロックは読み込まれていないため、この腕は一度も出ません）");
                }
                else if (when.NeighborFacing is not null && !facingGroups.Contains(when.NeighborGroup))
                {
                    // 隣の形が向きを持たないと、when.facing の条件は決して合わず、この腕は黙って一度も出ない（#104）
                    _report.Warn($"{file}: when.facing を書いた腕の隣（グループ {when.NeighborGroup}）に向き付きの形がありません（shape.facing が無いので、この腕は一度も出ません）");
                }
            }
        }
    }

    // 行動定義に効果（on_enter）・見た目（animation）・信号（signal）のどれも無ければ、そのブロックは動きも見た目も出ない（#116）。
    // 警告に留め、登録は残す（空の定義を意図して置く mod を壊さないため）。作用を捨てる検査（ResolveBehaviorBlocks）より後に調べる。
    private void WarnEffectFreeBehaviors()
    {
        foreach (var (file, block, behavior) in _blockBehaviors)
        {
            // 容器（container）は中身の出し入れで役に立つので、効果が無くても動きが出ないとは言わない
            if (!_behaviors.TryGet(behavior, out var def) || HasObservableEffect(def) || def.ContainerCapacity is not null) continue;
            _report.Warn($"{file}: ブロック {block} の behavior {behavior} は効果が無い（どの状態も on_enter・animation・signal を持たない）ので、このブロックに動きは出ません");
        }
    }

    private static bool HasObservableEffect(BehaviorDefinition def)
        => def.States.Values.Any(s => s.OnEnter.Count > 0 || s.Animation is not null || s.Signal is not null);

    // 全 mod の blocks/*.json から shape.group を集める。読めない・JSON として壊れたファイルは黙って飛ばす（警告は LoadBlocks が出す）。
    private HashSet<string> CollectShapeGroups(string[] mods)
    {
        var groups = new HashSet<string>(StringComparer.Ordinal);
        foreach (var mod in mods)
        {
            foreach (var file in JsonFiles(Path.Combine(mod, "blocks")))
            {
                string text;
                try { text = File.ReadAllText(file, StrictUtf8); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or SecurityException or DecoderFallbackException) { continue; }
                try
                {
                    using var doc = JsonDocument.Parse(text);
                    if (doc.RootElement.ValueKind == JsonValueKind.Object
                        && doc.RootElement.TryGetProperty("shape", out var sh)
                        && sh.ValueKind == JsonValueKind.Object
                        && sh.TryGetProperty("group", out var g)
                        && g.ValueKind == JsonValueKind.String
                        && g.GetString() is { Length: > 0 } name)
                        groups.Add(name);
                }
                // 孤立サロゲートを含む文字列は GetString が InvalidOperationException を投げる（#139）。警告は LoadBlocks が出す。
                catch (Exception ex) when (ex is JsonException or InvalidOperationException) { }
            }
        }
        return groups;
    }

    // random_tick が指すブロックは、全ブロックの登録後に確かめる（後の mod のブロックも指せる）
    private void WarnUnregisteredRandomTickBlocks()
    {
        for (int id = 0; id < _blocks.Count; id++)
        {
            var def = _blocks.Get((ushort)id);
            if (def.RandomTick is not { } rules) continue;
            var names = rules.SelectMany(r => new[] { r.Replace, r.Spread?.Block }
                .Concat(r.Disconnected?.From ?? Array.Empty<string>())
                .Concat(r.Disconnected?.Through ?? Array.Empty<string>()));
            foreach (var name in names.OfType<string>().Distinct().Where(n => !_blocks.TryIdOf(n, out _)))
                _report.Warn($"{_blockFiles.GetValueOrDefault(def.Name, def.Name)}: random_tick のブロックが登録されていないため、その指定は使いません: {name}");
        }
    }

    private void LoadBlocks(string[] mods, string modDir, string dir, IReadOnlySet<string> knownGroups)
    {
        WarnIgnoredEntries(dir, "ブロック");
        foreach (var file in JsonFiles(dir))
        {
            var text = ReadFile(file);
            if (text is null) continue;
            BlockDefinition? def;
            string error;
            var notes = new List<string>();
            try { def = BlockJson.Parse(text, out error, knownGroups, notes); }
            catch (Exception ex) { def = null; error = "想定外のエラー: " + ex.Message; }
            foreach (var n in notes) _report.Warn($"{file}: {n}");
            if (def is null) { _report.Warn($"{file}: {error}"); continue; }
            WarnIfNamespaceDiffers(file, modDir, def.Name);
            if (def.Name == "base:air") { _report.Warn($"{file}: base:air は自動登録済みのため無視します"); continue; }
            if (_blocks.TryIdOf(def.Name, out _)) { _report.Warn($"{file}: ブロック ID が重複しています: {def.Name}{DuplicateKeptNote(_blockFiles, def.Name)}"); continue; }
            if (def.Behavior is { } bh && !_behaviors.TryGet(bh, out _))
            {
                _report.Warn($"{file}: behavior が存在しない行動定義を指しています: {bh}");
                def = def with { Behavior = null };
            }
            // 面は texture より先に解決する（texture を使うかは有効な面の数で決まる）。採用した絵のパスは Register が成功してから入れる。
            var facePaths = new Dictionary<string, string>(StringComparer.Ordinal);
            // 同名の絵の重複警告は、登録できて実際にその絵を採用したときだけ出す（拒否された定義の警告を出さないため）。
            var dupWarnings = new Dictionary<string, string>(StringComparer.Ordinal);
            if (def.Faces is not null) def = def with { Faces = ResolveFaces(file, def, mods, facePaths, dupWarnings) };
            // 有効な面の絵が 3 面とも揃っていれば texture は描画に使われない（BlockFace は 3 つだけ）。使わない texture は絵の升を数えないよう捨てる。
            if (def.Faces is { Top: not null, Side: not null, Bottom: not null })
            {
                // 面が揃っていても texture の未知の模様は書き間違いなので警告する（描画には使わないが、後の検査は通らないため先に行う）。
                if (def.Texture is { } unused && !TextureAtlasLayout.IsArt(unused) && !TextureAtlasLayout.IsKnown(unused))
                    _report.Warn($"{file}: texture が未知の模様です: {unused}{KnownPatternsNote()}");
                // 未知でない texture も使われないので、黙って捨てず理由を警告する（#481）。未知の場合は上の警告だけにする
                else if (def.Texture is { } ignored)
                    _report.Warn($"{file}: textures の 3 面がそろっているため texture は使われません: {ignored}");
                def = def with { Texture = null };
            }
            string? artName = null;
            string? artPath = null;
            if (def.Texture is { } tx && TextureAtlasLayout.IsArt(tx))
            {
                artName = tx.Substring(TextureAtlasLayout.ArtPrefix.Length);
                artPath = FindArtTexture(mods, artName, dupWarnings);
                if (artPath is null)
                {
                    _report.Warn($"{file}: texture の絵が見つかりません（textures/{artName}.png）: {tx}");
                    def = def with { Texture = null };
                    artName = null;
                }
                else if (!_blocks.ArtTextureNames.Contains(artName)
                    && _blocks.ArtTextureNames.Count >= TextureAtlasLayout.ArtCapacity)
                {
                    _report.Warn($"{file}: 絵を入れる場所が足りないため、texture の絵 {tx} は使いません（絵は全部で最大 {TextureAtlasLayout.ArtCapacity} 個）");
                    def = def with { Texture = null };
                    artName = null;
                }
            }
            else if (def.Texture is { } pattern && !TextureAtlasLayout.IsKnown(pattern))
            {
                _report.Warn($"{file}: texture が未知の模様です: {pattern}{KnownPatternsNote()}");
                def = def with { Texture = null };
            }
            try
            {
                _blocks.Register(def);
                _blockFiles[def.Name] = file;
                if (def.Shape is not null) _shapedBlocks.Add((file, def));
                if (def.Behavior is { } registeredBehavior) _blockBehaviors.Add((file, def.Name, registeredBehavior));
                var adopted = new List<string>();
                if (artName is not null && artPath is not null) { _artTexturePaths[artName] = artPath; adopted.Add(artName); }
                foreach (var (name, path) in facePaths) { _artTexturePaths[name] = path; adopted.Add(name); }
                foreach (var name in adopted)
                    if (dupWarnings.TryGetValue(name, out var msg) && _warnedDuplicateArt.Add(name)) _report.Warn($"{file}: {msg}");
            }
            catch (InvalidOperationException ex) { _report.Warn($"{file}: 登録できません: {ex.Message}"); }
        }
    }

    // 面ごとの texture（top / side / bottom）を解決する。texture と同じ判定を面ごとに行い、不正な面はその面だけ null に戻して警告する。
    // 新しい絵の升が空きを超えるなら、その定義の面を全部捨てる（一部の面だけ絵にしない）。全面が null なら null を返す。
    // 採用した絵の名前 → パスは paths に入れる（呼び出し側が登録の成功後に _artTexturePaths へ入れる）。
    private BlockFaceTextures? ResolveFaces(string file, BlockDefinition def, string[] mods, Dictionary<string, string> paths, Dictionary<string, string> dupWarnings)
    {
        string[] faceKeys = { "top", "side", "bottom" };
        string?[] values = { def.Faces!.Top, def.Faces.Side, def.Faces.Bottom };
        for (int f = 0; f < values.Length; f++)
        {
            var value = values[f];
            if (value is null) continue;
            if (TextureAtlasLayout.IsArt(value))
            {
                var artName = value.Substring(TextureAtlasLayout.ArtPrefix.Length);
                var artPath = FindArtTexture(mods, artName, dupWarnings);
                if (artPath is null)
                {
                    _report.Warn($"{file}: textures.{faceKeys[f]} の絵が見つかりません（textures/{artName}.png）: {value}");
                    values[f] = null;
                }
                else paths[artName] = artPath;
            }
            else if (!TextureAtlasLayout.IsKnown(value))
            {
                _report.Warn($"{file}: textures.{faceKeys[f]} が未知の模様です: {value}{KnownPatternsNote()}");
                values[f] = null;
            }
        }

        // 絵の升は使う texture と残った面の新しい名前を合わせて数える。超えるなら面を全部捨てる。
        // texture を数えるのは、有効でない面があり（3 面揃えば使わない）、絵が見つかって升に入るときだけ。
        var names = new HashSet<string>(StringComparer.Ordinal);
        if (values.Any(v => v is null) && def.Texture is { } tex && TextureAtlasLayout.IsArt(tex))
        {
            var texName = tex.Substring(TextureAtlasLayout.ArtPrefix.Length);
            if (FindArtTexture(mods, texName, dupWarnings) is not null
                && (_blocks.ArtTextureNames.Contains(texName) || _blocks.ArtTextureNames.Count < TextureAtlasLayout.ArtCapacity))
                names.Add(texName);
        }
        foreach (var v in values)
            if (TextureAtlasLayout.IsArt(v)) names.Add(v!.Substring(TextureAtlasLayout.ArtPrefix.Length));
        var newCount = names.Count(n => !_blocks.ArtTextureNames.Contains(n));
        if (_blocks.ArtTextureNames.Count + newCount > TextureAtlasLayout.ArtCapacity)
        {
            _report.Warn($"{file}: 絵を入れる場所が足りないため、textures の絵 {string.Join("、", names.Where(n => !_blocks.ArtTextureNames.Contains(n)))} は使いません（絵は全部で最大 {TextureAtlasLayout.ArtCapacity} 個）");
            paths.Clear();
            return null;
        }

        if (values.All(v => v is null)) return null;
        return new BlockFaceTextures(values[0], values[1], values[2]);
    }

    // 絵の PNG を全 mod から名前順に探し、最初に見つかったフルパスを返す。無ければ null。
    // 同じ名前の絵が後の mod にもあれば、捨てる側と採用する側のフォルダ名を書いた警告文を dupWarnings に入れる（先勝ちは変えない）。
    // 警告を出すかどうかは呼び出し側が決める（定義が登録され、その絵を採用したときだけ出す）。
    private string? FindArtTexture(string[] mods, string name, Dictionary<string, string> dupWarnings)
    {
        string? found = null;
        string? firstMod = null;
        var dropped = new List<string>();
        for (int i = 0; i < mods.Length; i++)
        {
            var path = FindPngInTextures(Path.Combine(mods[i], "textures"), name);
            if (path is null) continue;
            if (found is null) { found = path; firstMod = Path.GetFileName(mods[i]); }
            else dropped.Add(Path.GetFileName(mods[i]));
        }
        if (dropped.Count > 0)
        {
            var all = string.Join("、", new[] { firstMod! }.Concat(dropped).Select(m => $"'{m}'"));
            var rest = string.Join("、", dropped.Select(m => $"'{m}'"));
            dupWarnings[name] = $"絵 '{name}' が mod {all} にあります。先に読んだ '{firstMod}' の絵を使い、{rest} の絵は捨てます";
        }
        return found;
    }

    // textures フォルダの <name>.png を探す。拡張子は大文字小文字を区別しない（JSON 側の .json 判定と同じ）。
    // 名前そのもの（.png の前）は完全一致。同じ名前が大文字小文字違いで複数あれば、完全一致の .png を優先する。
    private string? FindPngInTextures(string dir, string name) =>
        FindPngIn(dir, name, d => Directory.GetFiles(d), msg => _report.Warn(msg));

    // 読めない textures フォルダは黙って無視せず、warn で理由を残す（#373）。見つからない場合の null は変えない。
    internal static string? FindPngIn(string dir, string name, Func<string, string[]> listFiles, Action<string> warn)
    {
        try
        {
            if (!Directory.Exists(dir)) return null;
            var exactName = name + ".png";
            string? fallback = null;
            foreach (var f in listFiles(dir))
            {
                var fileName = Path.GetFileName(f);
                // Windows など大文字小文字を区別しない FS では File.Exists(name + ".png") が .PNG にも一致するため、
                // ディスク上の実ファイル名を返すよう列挙結果で完全一致を優先する。
                if (string.Equals(fileName, exactName, StringComparison.Ordinal)) return f;
                if (fallback is null
                    && string.Equals(Path.GetExtension(fileName), ".png", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(Path.GetFileNameWithoutExtension(fileName), name, StringComparison.Ordinal))
                    fallback = f;
            }
            return fallback;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or SecurityException)
        {
            warn($"{dir}: textures フォルダを読めないため、絵 '{name}' を探せませんでした（{ex.Message}）");
            return null;
        }
    }

    private void LoadAnimations(string modDir, string dir)
    {
        foreach (var file in JsonFiles(dir))
        {
            var text = ReadFile(file);
            if (text is null) continue;
            AnimationDefinition? def;
            string error;
            var notes = new List<string>();
            try { def = AnimationJson.Parse(text, out error, notes); }
            catch (Exception ex) { def = null; error = "想定外のエラー: " + ex.Message; }
            foreach (var n in notes) _report.Warn($"{file}: {n}");
            if (def is null) { _report.Warn($"{file}: {error}"); continue; }
            WarnIfNamespaceDiffers(file, modDir, def.Id);
            try { _animations.Register(def); }
            catch (InvalidOperationException ex) { _report.Warn($"{file}: 登録できません: {ex.Message}"); }
        }
    }

    private string BehaviorFileOf(string id) => _behaviorFiles.TryGetValue(id, out var file) ? $"{file}: " : "";

    // 行動定義の状態が指す animation を解決し、存在しなければ null にして警告する
    private void ResolveBehaviorAnimations()
    {
        foreach (var def in _behaviors.All.ToList())
        {
            Dictionary<string, StateDefinition>? fixedStates = null;
            foreach (var (name, state) in def.States)
            {
                if (state.Animation is not { } anim || _animations.TryGet(anim, out _)) continue;
                _report.Warn($"{BehaviorFileOf(def.Id)}行動定義 {def.Id} の状態 {name}: animation が存在しないアニメーションを指しています: {anim}");
                fixedStates ??= new Dictionary<string, StateDefinition>(def.States);
                fixedStates[name] = state with { Animation = null };
            }
            if (fixedStates is not null) _behaviors.Replace(def with { States = fixedStates });
        }
    }

    // neighbor.block が存在しないブロックを指していたら、その条件を NeverCondition に置き換えて警告する。
    // on_enter の push.fill / retract.clear が存在しないブロックを指していたら、その値を null に置き換えて警告する（定義は残す）。
    private void ResolveBehaviorBlocks()
    {
        foreach (var def in _behaviors.All.ToList())
        {
            Dictionary<string, StateDefinition>? fixedStates = null;
            foreach (var (name, state) in def.States)
            {
                List<Transition>? fixedTransitions = null;
                for (var i = 0; i < state.Transitions.Count; i++)
                {
                    var t = state.Transitions[i];
                    var where = $"{JsonPath.Prop("states", name)}.transitions[{i}]";
                    var when = RewriteCondition(t.When, (c, negated) =>
                    {
                        if (c is not NeighborCondition { Block: { } block } || _blocks.TryIdOf(block, out _)) return c;
                        // NeverCondition は not の中では反転して常に真になる（not の数が奇数のとき）
                        var note = negated ? "。not の中のため、条件は常に真になる" : "";
                        _report.Warn($"{BehaviorFileOf(def.Id)}行動定義 {def.Id}: {where}: neighbor.block が存在しないブロックを指しています: {block}{note}");
                        return new NeverCondition();
                    });
                    if (ReferenceEquals(when, t.When)) continue;
                    fixedTransitions ??= new List<Transition>(state.Transitions);
                    fixedTransitions[i] = t with { When = when };
                }
                List<StateEffect>? fixedEffects = null;
                var dropped = new List<int>();
                for (var i = 0; i < state.OnEnter.Count; i++)
                {
                    var effect = state.OnEnter[i];
                    var effectWhere = $"{JsonPath.Prop("states", name)}.on_enter[{i}]";
                    var fixedEffect = effect;
                    if (effect is ReplaceEffect { Block: var replaceBlock } && !_blocks.TryIdOf(replaceBlock, out _))
                    {
                        _report.Warn($"{BehaviorFileOf(def.Id)}行動定義 {def.Id}: {effectWhere}.replace.block が存在しないブロックを指しています: {replaceBlock}。この作用は捨てます");
                        dropped.Add(i);
                        continue;
                    }
                    if (effect is AreaReplaceEffect { Block: var areaBlock } && !_blocks.TryIdOf(areaBlock, out _))
                    {
                        _report.Warn($"{BehaviorFileOf(def.Id)}行動定義 {def.Id}: {effectWhere}.area_replace.block が存在しないブロックを指しています: {areaBlock}。この作用は捨てます");
                        dropped.Add(i);
                        continue;
                    }
                    if (effect is SpreadEffect spread)
                    {
                        // into のうち存在しない名前は警告して捨てる。1 つも残らなければ作用ごと捨てる（replace と同じ扱い）
                        var known = spread.Into.Where(n => _blocks.TryIdOf(n, out _)).ToList();
                        if (known.Count != spread.Into.Count)
                        {
                            foreach (var unknown in spread.Into.Where(n => !_blocks.TryIdOf(n, out _)))
                                _report.Warn($"{BehaviorFileOf(def.Id)}行動定義 {def.Id}: {effectWhere}.spread.into が存在しないブロックを指しています: {unknown}");
                        }
                        if (known.Count == 0)
                        {
                            _report.Warn($"{BehaviorFileOf(def.Id)}行動定義 {def.Id}: {effectWhere}.spread の into に存在するブロックが無いため、この作用は捨てます");
                            dropped.Add(i);
                            continue;
                        }
                        if (known.Count != spread.Into.Count) fixedEffect = spread with { Into = known };
                    }
                    else if (effect is PushEffect { Fill: { } fill } push && !_blocks.TryIdOf(fill, out _))
                    {
                        _report.Warn($"{BehaviorFileOf(def.Id)}行動定義 {def.Id}: {effectWhere}.push.fill が存在しないブロックを指しています: {fill}");
                        fixedEffect = push with { Fill = null };
                    }
                    else if (effect is RetractEffect { Clear: { } clear } retract && !_blocks.TryIdOf(clear, out _))
                    {
                        _report.Warn($"{BehaviorFileOf(def.Id)}行動定義 {def.Id}: {effectWhere}.retract.clear が存在しないブロックを指しています: {clear}");
                        fixedEffect = retract with { Clear = null };
                    }
                    if (ReferenceEquals(fixedEffect, effect)) continue;
                    fixedEffects ??= new List<StateEffect>(state.OnEnter);
                    fixedEffects[i] = fixedEffect;
                }
                // 捨てる作用は後ろから消す（添字は元の on_enter の並びのまま）
                for (var d = dropped.Count - 1; d >= 0; d--)
                {
                    fixedEffects ??= new List<StateEffect>(state.OnEnter);
                    fixedEffects.RemoveAt(dropped[d]);
                }
                if (fixedTransitions is null && fixedEffects is null) continue;
                fixedStates ??= new Dictionary<string, StateDefinition>(def.States);
                fixedStates[name] = state with
                {
                    Transitions = fixedTransitions ?? state.Transitions,
                    OnEnter = fixedEffects ?? state.OnEnter,
                };
            }
            if (fixedStates is not null) _behaviors.Replace(def with { States = fixedStates });
        }
    }

    // interact_items の名前をアイテム ID に解決する。未知の名前は警告して捨てる。
    // 名前が一つでもあるのに ID が一つも解決できなければ、その定義は持ち物では操作できない（空の一覧＝何でも可、にはしない）。
    private void ResolveInteractItems()
    {
        foreach (var def in _behaviors.All.ToList())
        {
            if (def.InteractItemNames.Count == 0) continue;
            var ids = new HashSet<ushort>();
            foreach (var name in def.InteractItemNames)
            {
                if (_items.TryIdOf(name, out var id)) ids.Add(id);
                else _report.Warn($"{BehaviorFileOf(def.Id)}行動定義 {def.Id}: interact_items が存在しないアイテムを指しています（この持ち物では操作できません）: {name}");
            }
            _behaviors.Replace(def with { InteractItemIds = ids });
        }
    }

    // has（条件）か take / give（遷移先の on_enter）が存在しないアイテムを指す遷移は、条件ごと NeverCondition にする。
    // 作用だけ消すと材料なしで give できてしまい、葉の置き換えは not の中で常に真になるため。
    // 持ち物を使うのに右クリックを必須にしていない遷移は、操作者がいないと起きないので警告する。
    private void ResolveBehaviorItems()
    {
        foreach (var def in _behaviors.All.ToList())
        {
            Dictionary<string, StateDefinition>? fixedStates = null;
            foreach (var (name, state) in def.States)
            {
                List<Transition>? fixedTransitions = null;
                for (var i = 0; i < state.Transitions.Count; i++)
                {
                    var t = state.Transitions[i];
                    var where = $"{JsonPath.Prop("states", name)}.transitions[{i}]";
                    var effectItems = def.States[t.To].OnEnter.Select(e => e switch
                    {
                        TakeEffect take => take.Item,
                        GiveEffect give => give.Item,
                        _ => null,
                    }).OfType<string>().ToList();
                    var items = ConditionItems(t.When).Concat(effectItems).Distinct().ToList();
                    if (items.Count == 0) continue;
                    var unknown = items.Where(x => !_items.TryIdOf(x, out _)).ToList();
                    // any の枝の has だけは、その枝を偽にして他の枝を生かす。それ以外（トップレベル・all・not の中・作用）は遷移ごと止める。
                    var strictUnknown = ConditionItemsOutsideAny(t.When).Concat(effectItems)
                        .Where(x => !_items.TryIdOf(x, out _)).ToList();
                    if (strictUnknown.Count > 0)
                    {
                        _report.Warn($"{BehaviorFileOf(def.Id)}行動定義 {def.Id}: {where}: 存在しないアイテムを指すため、この遷移は起きません: {string.Join("、", unknown)}");
                        fixedTransitions ??= new List<Transition>(state.Transitions);
                        fixedTransitions[i] = t with { When = new NeverCondition() };
                    }
                    else if (unknown.Count > 0)
                    {
                        _report.Warn($"{BehaviorFileOf(def.Id)}行動定義 {def.Id}: {where}: 存在しないアイテムを指す any の枝は、この枝だけ起きません: {string.Join("、", unknown)}");
                        fixedTransitions ??= new List<Transition>(state.Transitions);
                        fixedTransitions[i] = t with { When = FalseUnknownHasInAny(t.When, underAny: false) };
                    }
                    else if (!RequiresInteract(t.When))
                    {
                        _report.Warn($"{BehaviorFileOf(def.Id)}行動定義 {def.Id}: {where}: has / take / give は右クリックのあったティックでだけ判定されるため、この遷移は右クリックのあったティック以外では起きません（右クリックで起こす意図なら player_interact を書いてください）");
                    }
                }
                if (fixedTransitions is null) continue;
                fixedStates ??= new Dictionary<string, StateDefinition>(def.States);
                fixedStates[name] = state with { Transitions = fixedTransitions };
            }
            if (fixedStates is not null) _behaviors.Replace(def with { States = fixedStates });
        }
    }

    private static IEnumerable<string> ConditionItems(Condition c) => c switch
    {
        HasItemCondition has => new[] { has.Item },
        AllCondition all => all.Items.SelectMany(ConditionItems),
        AnyCondition any => any.Items.SelectMany(ConditionItems),
        NotCondition not => ConditionItems(not.Inner),
        _ => Enumerable.Empty<string>(),
    };

    // any の直下の枝の中を除いて、アイテムを数える（not の中は除かない）。
    private static IEnumerable<string> ConditionItemsOutsideAny(Condition c) => c switch
    {
        HasItemCondition has => new[] { has.Item },
        AllCondition all => all.Items.SelectMany(ConditionItemsOutsideAny),
        AnyCondition => Enumerable.Empty<string>(),
        NotCondition not => ConditionItems(not.Inner),
        _ => Enumerable.Empty<string>(),
    };

    // any の枝（not の外）にある、存在しないアイテムの has を偽の葉（NeverCondition）に置き換える。
    private Condition FalseUnknownHasInAny(Condition c, bool underAny)
    {
        switch (c)
        {
            case HasItemCondition has when underAny && !_items.TryIdOf(has.Item, out _):
                return new NeverCondition();
            case AllCondition all:
            {
                var items = all.Items.Select(x => FalseUnknownHasInAny(x, underAny)).ToList();
                return items.Zip(all.Items).All(p => ReferenceEquals(p.First, p.Second)) ? c : new AllCondition(items);
            }
            case AnyCondition any:
            {
                var items = any.Items.Select(x => FalseUnknownHasInAny(x, true)).ToList();
                return items.Zip(any.Items).All(p => ReferenceEquals(p.First, p.Second)) ? c : new AnyCondition(items);
            }
            // not の中に未知アイテムがあるときは、not の葉だけを偽にすると not が真になり枝が常に生きる。
            // そのため not ごと偽にして、この枝だけ起きないようにする（トップレベルの not と同じ扱い）。
            case NotCondition not when ConditionItems(not.Inner).Any(x => !_items.TryIdOf(x, out _)):
                return new NeverCondition();
            default:
                return c;
        }
    }

    // 右クリックなしでは真にならない条件か。
    private static bool RequiresInteract(Condition c) => c switch
    {
        PlayerInteractCondition => true,
        AllCondition all => all.Items.Any(RequiresInteract),
        AnyCondition any => any.Items.All(RequiresInteract),
        _ => false,
    };

    // 条件を再帰的に歩き、葉に fix を適用する。変わらなければ元の参照を返す。
    // fix の第 2 引数 negated は、葉が not の中に奇数回入っているかどうか（true なら意味が反転する）。
    private static Condition RewriteCondition(Condition c, Func<Condition, bool, Condition> fix, bool negated = false)
    {
        switch (c)
        {
            case AllCondition all:
            {
                var items = all.Items.Select(x => RewriteCondition(x, fix, negated)).ToList();
                return items.Zip(all.Items).All(p => ReferenceEquals(p.First, p.Second)) ? c : new AllCondition(items);
            }
            case AnyCondition any:
            {
                var items = any.Items.Select(x => RewriteCondition(x, fix, negated)).ToList();
                return items.Zip(any.Items).All(p => ReferenceEquals(p.First, p.Second)) ? c : new AnyCondition(items);
            }
            case NotCondition not:
            {
                var inner = RewriteCondition(not.Inner, fix, !negated);
                return ReferenceEquals(inner, not.Inner) ? c : new NotCondition(inner);
            }
            default:
                return fix(c, negated);
        }
    }

    // initial から遷移をたどって入れない状態を警告する。条件の真偽は見ないが、必ず偽の条件の遷移はたどらない。
    private void WarnUnreachableStates()
    {
        foreach (var def in _behaviors.All)
        {
            var seen = new HashSet<string> { def.Initial };
            var stack = new Stack<string>();
            stack.Push(def.Initial);
            while (stack.Count > 0)
            {
                if (!def.States.TryGetValue(stack.Pop(), out var state)) continue;
                foreach (var t in state.Transitions)
                    if (!IsAlwaysFalse(t.When) && seen.Add(t.To)) stack.Push(t.To);
            }
            foreach (var name in def.States.Keys)
                if (!seen.Contains(name))
                    _report.Warn($"{BehaviorFileOf(def.Id)}行動定義 {def.Id}: 状態 {name} は initial（{def.Initial}）からどの遷移でも入れません");
        }
    }

    // 条件が必ず偽か（never、all の中に必ず偽がある、any の全部が必ず偽）。エンジンの評価（all = Every、any = Any）と同じ読み方。
    private static bool IsAlwaysFalse(Condition c) => c switch
    {
        NeverCondition => true,
        AllCondition all => all.Items.Any(IsAlwaysFalse),
        AnyCondition any => any.Items.All(IsAlwaysFalse),
        _ => false,
    };

    private void LoadBehaviors(string modDir, string dir)
    {
        foreach (var file in JsonFiles(dir))
        {
            var text = ReadFile(file);
            if (text is null) continue;
            BehaviorDefinition? def;
            string error;
            var notes = new List<string>();
            try { def = BehaviorJson.Parse(text, out error, notes, Stats); }
            catch (Exception ex) { def = null; error = "想定外のエラー: " + ex.Message; }
            foreach (var n in notes) _report.Warn($"{file}: {n}");
            if (def is null) { _report.Warn($"{file}: {error}"); continue; }
            WarnIfNamespaceDiffers(file, modDir, def.Id);
            try { _behaviors.Register(def); _behaviorFiles[def.Id] = file; }
            catch (InvalidOperationException ex) { _report.Warn($"{file}: 登録できません: {ex.Message}"); }
        }
    }

    private void LoadItems(string modDir, string dir)
    {
        WarnIgnoredEntries(dir, "アイテム");
        foreach (var file in JsonFiles(dir))
        {
            var text = ReadFile(file);
            if (text is null) continue;
            ItemJson.Raw? raw;
            string error;
            var notes = new List<string>();
            try { raw = ItemJson.Parse(text, out error, notes); }
            catch (Exception ex) { raw = null; error = "想定外のエラー: " + ex.Message; }
            foreach (var n in notes) _report.Warn($"{file}: {n}");
            if (raw is null) { _report.Warn($"{file}: {error}"); continue; }
            WarnIfNamespaceDiffers(file, modDir, raw.Value.Id);
            if (_items.TryIdOf(raw.Value.Id, out _)) { _report.Warn($"{file}: アイテム ID が重複しています: {raw.Value.Id}{DuplicateKeptNote(_itemFiles, raw.Value.Id)}"); continue; }

            ushort? places = null;
            if (raw.Value.PlacesBlock is { } name)
            {
                if (!_blocks.TryIdOf(name, out var blockId))
                {
                    _report.Warn($"{file}: places_block が存在しないブロックを指しています: {name}");
                    continue;
                }
                if (blockId == PlaceableSlots.AirId)
                {
                    _report.Warn($"{file}: places_block に空気（base:air）は書けないため無視します");
                }
                else places = blockId;
            }
            try { _items.Register(new ItemDefinition(raw.Value.Id, places)); _itemFiles[raw.Value.Id] = file; }
            catch (InvalidOperationException ex) { _report.Warn($"{file}: 登録できません: {ex.Message}"); }
        }
    }

    /// <summary>読み込み済みのレシピ（mods/&lt;ns&gt;/recipes/*.json）。</summary>
    public RecipeRegistry Recipes => _recipes;

    // mods/<ns>/recipes/*.json を読む。材料と完成品の項目は全 mod の項目を読んだ後に解決する。無効なファイルは読み飛ばす。
    private void LoadRecipes(string modDir, string dir)
    {
        foreach (var file in JsonFiles(dir))
        {
            var text = ReadFile(file);
            if (text is null) continue;
            RecipeJson.Raw? raw;
            string error;
            try { raw = RecipeJson.Parse(text, out error); }
            catch (Exception ex) { raw = null; error = "想定外のエラー: " + ex.Message; }
            if (raw is null) { _report.Warn($"{file}: {error}"); continue; }
            var r = raw.Value;
            WarnIfNamespaceDiffers(file, modDir, r.Id);

            var ingredients = new List<RecipeIngredient>();
            string? missing = null;
            foreach (var ing in r.Ingredients)
            {
                if (_items.TryIdOf(ing.Item, out var itemId)) ingredients.Add(new RecipeIngredient(itemId, ing.Count));
                else { missing = ing.Item; break; }
            }
            if (missing is not null) { _report.Warn($"{file}: 材料のアイテムが存在しない: {missing}"); continue; }
            if (!_items.TryIdOf(r.Result.Item, out var resultId))
            { _report.Warn($"{file}: 完成品のアイテムが存在しない: {r.Result.Item}"); continue; }

            try
            {
                _recipes.Register(new RecipeDefinition(r.Id, r.Station, ingredients, new RecipeIngredient(resultId, r.Result.Count)));
                _recipeFiles[r.Id] = file;
            }
            catch (InvalidOperationException ex) { _report.Warn($"{file}: 登録できません: {ex.Message}{DuplicateKeptNote(_recipeFiles, r.Id)}"); }
        }
    }

    // レシピの station と、作業台の craft（CraftEffect）の station を照合する。合わないものは読み込みを止めず、警告だけ出す。
    private void WarnStationMismatches()
    {
        var craftStations = new HashSet<string>(StringComparer.Ordinal);
        foreach (var def in _behaviors.All)
            foreach (var state in def.States.Values)
                foreach (var effect in state.OnEnter)
                    if (effect is CraftEffect craft) craftStations.Add(craft.Station);
        var recipeStations = new HashSet<string>(StringComparer.Ordinal);
        foreach (var recipe in _recipes.All) recipeStations.Add(recipe.Station);

        foreach (var recipe in _recipes.All)
            if (!craftStations.Contains(recipe.Station))
            {
                var file = _recipeFiles.GetValueOrDefault(recipe.Id, "");
                _report.Warn($"{file}: レシピ {recipe.Id} の作業台 {recipe.Station} に一致する craft がどの行動定義にもありません。このレシピは作られません");
            }

        foreach (var def in _behaviors.All)
        {
            var warned = new HashSet<string>(StringComparer.Ordinal);
            foreach (var state in def.States.Values)
                foreach (var effect in state.OnEnter)
                    if (effect is CraftEffect craft && !recipeStations.Contains(craft.Station) && warned.Add(craft.Station))
                        _report.Warn($"{BehaviorFileOf(def.Id)}行動定義 {def.Id}: craft の作業台 {craft.Station} に一致するレシピがありません。この作業台では何も作られません");
        }
    }

    // ID 重複の警告に付ける「残した方のファイル」の説明。記録がないもの（自動登録など）は付けない。
    // 模様の名前の警告に付ける、使える模様の一覧（texture は模様か絵の名前だけを受ける）
    private static string KnownPatternsNote() => $"（使える模様: {string.Join("、", ProceduralTile.Patterns)}）";

    private static string DuplicateKeptNote(Dictionary<string, string> filesById, string id)
        => filesById.TryGetValue(id, out var kept) ? $"（{kept} の定義を使い、このファイルは読み飛ばします）" : "";

    private void LoadEntities(string modDir, string dir)
    {
        foreach (var file in JsonFiles(dir))
        {
            var text = ReadFile(file);
            if (text is null) continue;
            EntityDefinition? def;
            string error;
            var notes = new List<string>();
            try { def = EntityJson.Parse(text, out error, notes); }
            catch (Exception ex) { def = null; error = "想定外のエラー: " + ex.Message; }
            foreach (var n in notes) _report.Warn($"{file}: {n}");
            if (def is null) { _report.Warn($"{file}: {error}"); continue; }
            WarnIfNamespaceDiffers(file, modDir, def.Id);
            if (def.Behavior is { } bh && !_behaviors.TryGet(bh, out _))
            {
                _report.Warn($"{file}: behavior が存在しない行動定義を指しています: {bh}");
                def = def with { Behavior = null };
            }
            if (!Entities.TryAdd(def)) _report.Warn($"{file}: エンティティ ID が重複しています: {def.Id}{DuplicateKeptNote(_entityFiles, def.Id)}");
            else _entityFiles[def.Id] = file;
        }
    }

    // フォルダが無ければ空。ファイル名順。
    // 直下の .json 以外のファイルと、JSON を含むサブフォルダを警告する。読まれないので、黙って消えて見えないように（#132）。
    // 隠しファイル（"." で始まる）は macOS などが作るため警告しない（JsonFiles と同じ）。
    private void WarnIgnoredEntries(string dir, string kind)
    {
        if (!Directory.Exists(dir)) return;
        try
        {
            foreach (var f in Directory.GetFiles(dir))
            {
                if (Path.GetFileName(f).StartsWith('.')) continue;
                if (!string.Equals(Path.GetExtension(f), ".json", StringComparison.OrdinalIgnoreCase))
                    _report.Warn($"{f}: .json ではないので読みません（{kind}は JSON の定義だけ読みます）");
            }
            foreach (var sub in Directory.GetDirectories(dir))
            {
                if (Path.GetFileName(sub).StartsWith('.')) continue;
                if (JsonFiles(sub).Any())
                    _report.Warn($"{sub}: サブフォルダの中の{kind}は読みません。{Path.GetFileName(dir)} フォルダの直下に置いてください");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or SecurityException)
        {
            _report.Warn($"フォルダを読めません: {dir}（{ex.Message}）");
        }
    }

    private IEnumerable<string> JsonFiles(string dir)
    {
        try
        {
            if (!Directory.Exists(dir)) return Array.Empty<string>();
            // 拡張子は大文字小文字を区別しない（Linux の "*.json" は .JSON に一致しないため、全件列挙して絞る）。
            // "." で始まる隠しファイルは読まない（"._" は macOS の AppleDouble、".DS_Store.json" などもこれに含む）。警告も出さない。
            var files = Directory.GetFiles(dir)
                .Where(f => !Path.GetFileName(f).StartsWith('.'))
                .Where(f => string.Equals(Path.GetExtension(f), ".json", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            Array.Sort(files, StringComparer.Ordinal);
            return files;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or SecurityException)
        {
            _report.Warn($"フォルダを読めません: {dir}（{ex.Message}）");
            return Array.Empty<string>();
        }
    }

    // 不正な UTF-8 を U+FFFD に置き換えず例外にする。BOM 付きでも厳密なままにするため、BOM を持つ設定にする。
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true);

    private string? ReadFile(string file)
    {
        try { return File.ReadAllText(file, StrictUtf8); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or SecurityException)
        {
            _report.Warn($"{file}: 読み込みに失敗した（{ex.Message}）");
            return null;
        }
        catch (DecoderFallbackException)
        {
            _report.Warn($"{file}: UTF-8 として不正なバイト列があるため読み込みません");
            return null;
        }
    }
}
