using System.Collections.Generic;
using Godot;
using SandBox.Core;
using SandBox.Core.Art;

namespace SandBox.GodotLayer;

/// <summary>ワールドを作り、チャンクの読込・解放とメッシュ更新を毎フレーム進める。</summary>
public partial class Main : Node3D
{
    private const int SurfaceY = 8;
    /// <summary>ワールド情報が無いときの初期シード。</summary>
    private const long DefaultSeed = 12345;

    /// <summary>
    /// 1フレームに作り直すチャンク数の上限。
    /// この [Export] の既定値（4/4）は、起動時に適用するグラフィックプリセットが上書きする。
    /// </summary>
    [Export] public int MaxRebuildPerFrame { get; set; } = 4;
    [Export] public int MaxGeneratePerFrame { get; set; } = 4;

    /// <summary>定期保存の間隔（秒）。user://world/autosave.json の設定を起動時に読む（無ければ 30 秒）。</summary>
    private double _saveIntervalSeconds = AutosaveSettings.DefaultIntervalSeconds;
    /// <summary>定期保存1回で保存するチャンク数の上限（残りは次回へ持ち越す）。終了時は上限なし。</summary>
    private const int MaxChunksPerPeriodicSave = 16;

    private readonly Dictionary<ChunkPos, ChunkNode> _nodes = new();
    private BlockRegistry _registry = null!;
    private World _world = null!;
    private ChunkManager _manager = null!;
    private PlayerController _player = null!;
    private TickScheduler _ticks = null!;
    private BehaviorEngine _engine = null!;
    private readonly ActiveBehaviorSet _active = new();
    private readonly AnimationRegistry _animations = new();
    private readonly ItemRegistry _items = new();
    private readonly Dictionary<ushort, BehaviorDefinition> _behaviorByBlock = new();
    /// <summary>メッシュから外し、AnimatedBlockNode で描くブロック ID（アニメーションを持つ行動定義のブロック）。</summary>
    private readonly HashSet<ushort> _animatedBlockIds = new();
    private readonly Dictionary<WorldPos, AnimatedBlockNode> _animatedNodes = new();
    /// <summary>メッシュから隠すマス（アニメーションを持たないブロックの移動記録の To）。</summary>
    private readonly HashSet<WorldPos> _hiddenCells = new();
    /// <summary>前回 _hiddenCells を作ったときの記録。増減の差分でチャンクを作り直し対象にする。</summary>
    private HashSet<MotionRecord> _knownMotions = new();
    private int _motionVersion;
    /// <summary>記録を初めて見た時刻（Time.GetTicksMsec）。</summary>
    /// <summary>アニメーションを持たないブロックの滑らせ用の一時ノード。</summary>
    private readonly Dictionary<MotionRecord, AnimatedBlockNode> _motionNodes = new();
    /// <summary>Slide を設定した _animatedNodes の位置（記録が消えたら 0 に戻す）。</summary>
    private readonly HashSet<WorldPos> _slidAnimated = new();
    private WorldSaveService _save = null!;
    private readonly AutosaveRunner _autosave = new();
    private PersistentWorldGenerator _generator = null!;
    private string _worldInfoPath = "";
    /// <summary>
    /// world.json へ書いてよいか。読めない world.json を退避できなかった場合は false にし、
    /// 元のファイルを上書きしないよう、このセッション中はワールド情報を保存しない。
    /// </summary>
    private bool _worldInfoWritable = true;
    /// <summary>解放前の保存に失敗して読込を続けているチャンク。同じ警告を毎フレーム出さないために使う。</summary>
    private readonly HashSet<ChunkPos> _unloadSaveFailed = new();
    private long _seed;
    private string? _worldGenerator;
    /// <summary>読んだ "Generator" が文字列でなかったときの JSON 原文。保存時にそのまま書き戻す。</summary>
    private string? _worldGeneratorRaw;
    private double _saveTimer;
    private bool _exitSaved;
    private GraphicsPresetId _graphics = GraphicsPresets.Default;
    private string _graphicsPath = "";
    /// <summary>graphics.json へ書いてよいか。確認用の起動、または読めない設定を退避できなかった場合は false。</summary>
    private bool _graphicsWritable = true;
    private GraphicsHud? _hud;
    /// <summary>諦めた保存の件数を出し続ける行。件数が 0 になるまで消さない。</summary>
    private Label? _gaveUpLabel;
    private Godot.Environment _environment = null!;
    /// <summary>アートエディタのキャンバス。F4 で閉じても保持し、開き直すと続きから描ける。</summary>
    private ArtEditorSession? _artSession;
    private ArtEditorScreen _artScreen = null!;

    /// <summary>起動設定。AddChild の前に設定する。既定は通常起動と同じ。</summary>
    public GameConfig Config { get; set; } = new();

    // 開発用の後付け（GameConfig.OnReady）が使う、実行中の内部への読み取り口
    public World World => _world;
    public BlockRegistry Registry => _registry;
    public BehaviorEngine Engine => _engine;
    public PlayerController Player => _player;

    /// <summary><see cref="WorldGeneratorNames.Resolve"/> が返す名前に対応する生成器を作る。</summary>
    private IWorldGenerator CreateGenerator(string name) => name switch
    {
        WorldGeneratorNames.Flat => new FlatTerrainGenerator(_registry, SurfaceY),
        WorldGeneratorNames.TerrainOne => CreateTerrainOne(),
        _ => throw new System.InvalidOperationException($"生成器「{name}」の作り方が未登録。"),
    };

    /// <summary>terrain-1 の水面の高さ。開始位置の探索にも使う。</summary>
    private const int TerrainOneSeaLevel = 60;

    /// <summary>terrain-1 を作る。値は設計書（world-generation-design §4・§5.5）のとおり。鉱石は順に置くので順序を変えない。</summary>
    private TerrainOneGenerator CreateTerrainOne() => new(new TerrainOneSettings(
        Stone: RequireBlock("base:stone"), Dirt: RequireBlock("base:dirt"), Grass: RequireBlock("base:grass"),
        Water: RequireBlock("base:water"), Sand: RequireBlock("base:sand"),
        BaseHeight: 64, Amplitude: 8, NoiseCell: 32, SeaLevel: TerrainOneSeaLevel, FillerDepth: 3, ShoreBand: 0,
        Ores: new[]
        {
            new TerrainOre(RequireBlock("base:copper_ore"), MinY: 20, MaxY: 55, Attempts: 10, Size: 6),
            new TerrainOre(RequireBlock("base:gold_ore"), MinY: 5, MaxY: 30, Attempts: 2, Size: 4),
            new TerrainOre(RequireBlock("base:iron_ore"), MinY: 5, MaxY: 50, Attempts: 8, Size: 6),
        }));

    private ushort RequireBlock(string name) =>
        _registry.TryIdOf(name, out var id)
            ? id
            : throw new System.InvalidOperationException($"地形生成に必要なブロックが未登録です: {name}（本体 mod の読込に失敗している可能性があります）");

    public override void _Ready()
    {
        _registry = new BlockRegistry();

        // 最初に mod を読む（ブロック・アイテム・行動定義・アニメーション）。地形生成はここで登録された ID を使う
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        var structures = new StructureLibrary();
        var loader = new ModLoader(_registry, _items, report, behaviors, _animations, structures);
        loader.LoadMods(Config.ModsDir is { Length: > 0 } modsDir
                ? modsDir // 検査用: エンジン部分（mods/base）だけで動かすときなどに差し替える
                : ProjectSettings.GlobalizePath("res://mods"));
        // mod の絵（art:）を載せた atlas で材質を作る
        ChunkNode.Configure(BlockMaterialFactory.Create(AtlasTextureBuilder.Build(
            ArtTileLoader.Load(_registry.ArtTextureNames, loader.ArtTexturePaths))));
        // 水の材質（波と色の定数は Core から uniform で渡す）
        ChunkNode.ConfigureWater(WaterMaterialFactory.Create());
        // 開発用の起動（DevKit の起動口）ではプレイヤーのテンプレートを読まず、保存もしない
        StructureStore? structureStore = null;
        if (!IsIsolated())
        {
            structureStore = new StructureStore(ProjectSettings.GlobalizePath("user://structures"));
            structures.RefreshPlayer(structureStore, _registry, report);
        }
        foreach (var w in report.Warnings) GD.PushWarning(w);
        for (int id = 0; id < _registry.Count; id++)
        {
            var def = _registry.Get((ushort)id);
            if (def.Behavior is { } bh && behaviors.TryGet(bh, out var bd)) _behaviorByBlock[(ushort)id] = bd;
        }

        var saveDir = ProjectSettings.GlobalizePath("user://world");
        _save = new WorldSaveService(saveDir);
        _worldInfoPath = System.IO.Path.Combine(saveDir, "world.json");
        _saveIntervalSeconds = AutosaveSettings.LoadIntervalSeconds(System.IO.Path.Combine(saveDir, "autosave.json"));

        // 保存済みワールド情報があれば復元する。無ければ生成器と開始位置を決めてから新規作成して保存する。
        // 読めない場合は退避済みのファイルを残し、起動時には書かずに既定値をメモリ上だけで使う（R39）
        var load = WorldInfoStore.Load(_worldInfoPath);
        var playerStart = new Vector3(8, SurfaceY + 4, 8);
        long startTick = 0;
        _seed = DefaultSeed;
        switch (load.Status)
        {
            case WorldInfoLoadStatus.Ok:
                var info = load.Info!;
                _seed = info.Seed;
                // 読んだ生成器の名前は保存時にそのまま書き戻す（未知の名前でも world.json の値を消さない）
                _worldGenerator = info.Generator;
                _worldGeneratorRaw = info.GeneratorRawJson;
                foreach (var w in load.Warnings) GD.PushWarning(w);
                playerStart = new Vector3((float)info.PlayerX, (float)info.PlayerY, (float)info.PlayerZ);
                startTick = info.TickCount;
                break;
            case WorldInfoLoadStatus.Missing:
                foreach (var w in load.Warnings) GD.PushWarning(w);
                // 生成器を選べるのは新しいワールドだけ。保存済みチャンクがあれば flat のまま（継ぎ目を作らない）
                _worldGenerator = RequestedGenerator(saveDir);
                break;
            case WorldInfoLoadStatus.Unreadable:
                if (load.BackupPath != null)
                {
                    GD.PushWarning($"ワールド情報を読めないため既定値で起動する。元のファイルは {load.BackupPath} に退避した。理由: {load.Error}");
                }
                else
                {
                    // 退避していない元のファイルを上書きしないよう、このセッションではワールド情報を保存しない
                    _worldInfoWritable = false;
                    GD.PushWarning($"ワールド情報を読めず、元のファイルは退避していない。既定値で起動し、このセッションではワールド情報を保存しない。理由: {load.Error}");
                }
                break;
        }

        // 開発用の上書き（Config）が無ければ、world.json の名前を解決して生成器を選ぶ（未知の名前は flat）
        var baseGenerator = Config.WorldGeneratorFactory?.Invoke(_registry) ?? CreateGenerator(WorldGeneratorNames.Resolve(_worldGenerator));
        // world.json は最初のチャンク保存より前に、使う生成器の名前と開始位置を入れて書く
        if (load.Status == WorldInfoLoadStatus.Missing)
        {
            var flatStart = playerStart;
            if (Config.WorldGeneratorFactory is null && _worldGenerator == WorldGeneratorNames.TerrainOne)
            {
                var spawn = SpawnFinder.Find(baseGenerator, _seed, RequireBlock("base:water"), TerrainOneSeaLevel);
                playerStart = new Vector3((float)spawn.X, (float)spawn.Y, (float)spawn.Z);
            }
            // 名前を残せなければ、次回は flat になる。地形が食い違わないよう、このセッションも flat にする
            if (!TryCreateWorldInfo(playerStart) && _worldGenerator != null)
            {
                GD.PushWarning($"生成器「{_worldGenerator}」を保存できないため flat で起動する。");
                _worldGenerator = null;
                playerStart = flatStart;
                baseGenerator = CreateGenerator(WorldGeneratorNames.Flat);
            }
        }
        _generator = new PersistentWorldGenerator(_save, _registry, baseGenerator);
        _world = new World(_registry);
        // Undo の履歴はメモリだけに持つ（保存はしない）
        _world.Journal = new UndoJournal();
        // チャンクを 1 つも追加する前に動きを結び付ける。以後に追加されるチャンクは AddChunk 経由で登録される
        _world.BindBehaviors(_behaviorByBlock, _active);
        // 解放前に編集済みチャンクを保存する（R36）
        _manager = new ChunkManager(_world, _generator, _seed, save: _save, registry: _registry);
        // チャンクが World から外れる直前に、対応する ChunkNode を削除する
        _manager.OnUnloading += chunk =>
        {
            if (_nodes.Remove(chunk.Pos, out var node)) node.QueueFree();
            ReleaseAnimatedBlocks(chunk.Pos);
            _engine.Motions.RemoveChunk(chunk.Pos);
            ReleaseMotionNodes(chunk.Pos);
        };

        // いずれかの状態にアニメーションを持つブロックをメッシュから外し、ノードで描く
        _animatedBlockIds.Clear();
        _animatedBlockIds.UnionWith(AnimatedBlocks.Compute(_behaviorByBlock, _animations));
        _engine = new BehaviorEngine(_world, _behaviorByBlock, _active, _seed);
        _ticks = new TickScheduler(_world, _registry, startTick: startTick, engine: _engine);

        SetupGraphics();

        _player = GetNode<PlayerController>("Player");
        _player.Position = playerStart;
        // places_block を持つアイテムが置くブロックを、数字キー 1 で切り替えられるようにする
        var placeable = new List<ushort>();
        for (int i = 0; i < _items.Count; i++)
            if (_items.Get((ushort)i).PlacesBlock is { } placed && !placeable.Contains(placed)) placeable.Add(placed);
        _player.Setup(_world, _registry, _engine, placeable);
        // _hud は SetupGraphics の後に作られる（確認用の起動でも作る）
        _player.SetupStructures(structures, structureStore, _registry, msg => _hud?.ShowMessage(msg));
        _player.SetPlacementHint(text => _hud?.SetHintLine(text));

        _artSession = new ArtEditorSession();
        _artScreen = new ArtEditorScreen();
        AddChild(_artScreen);
        _artScreen.Setup(_artSession, Config.ArtRootDir);

        Config.OnReady?.Invoke(this);
    }

    /// <summary>
    /// 新しいワールドで使う生成器の名前。user://new-world.json の指定を読む。
    /// 指定が無い・新しいワールドでない・確認用の起動では null（flat）。
    /// </summary>
    private string? RequestedGenerator(string saveDir)
    {
        if (IsIsolated()) return null;
        var requested = NewWorld.LoadRequestedGenerator(ProjectSettings.GlobalizePath("user://new-world.json"), out var warning);
        if (warning != null) GD.PushWarning(warning);
        if (requested == null || NewWorld.IsNew(saveDir)) return requested;
        GD.PushWarning($"保存済みのデータがあるため、生成器の指定「{requested}」は使わず flat で起動する。");
        return null;
    }

    /// <summary>新しいワールドの world.json を書く。書けたら true。</summary>
    private bool TryCreateWorldInfo(Vector3 start)
    {
        try
        {
            var created = WorldInfoStore.Save(_worldInfoPath, new WorldInfo(_seed, start.X, start.Y, start.Z, 0, _worldGenerator));
            if (created.Ok) return true;
            GD.PushWarning($"ワールド情報の保存に失敗した: {created.Error}");
        }
        catch (System.IO.IOException e) { GD.PushWarning($"ワールド情報の保存に失敗した: {e.Message}"); }
        catch (System.UnauthorizedAccessException e) { GD.PushWarning($"ワールド情報の保存に失敗した: {e.Message}"); }
        return false;
    }

    /// <summary>F4 でアートエディタを開閉する。開いている間はプレイヤーの入力と移動を止める。</summary>
    private void ToggleArtEditor()
    {
        if (_artScreen.IsOpen)
        {
            _artScreen.Close();
            _player.SetEditing(false);
        }
        else
        {
            _artScreen.Open();
            _player.SetEditing(true);
        }
    }

    public override void _ExitTree()
    {
        // 開いたままのストロークがあれば閉じる
        _artSession?.Close();
    }

    /// <summary>グラフィック設定を読み、起動時のプリセットを当てる。確認用の起動では読まず・書かず Medium を当てる。</summary>
    private void SetupGraphics()
    {
        _environment = EnvironmentBuilder.Build(false);
        AddChild(new WorldEnvironment { Environment = _environment });
        if (GetNodeOrNull<DirectionalLight3D>("Sun") is { } sun) SunBuilder.Apply(sun);

        _graphicsPath = ProjectSettings.GlobalizePath("user://graphics.json");
        // 確認用の起動でも HUD を作る（置く向きなどの表示を画像に写すため）。設定の読み書きだけ行わない
        _hud = new GraphicsHud();
        AddChild(_hud);
        // 諦めた保存の件数は一時表示（ShowMessage）と違い、0 になるまで出し続ける
        var gaveUpLayer = new CanvasLayer();
        AddChild(gaveUpLayer);
        _gaveUpLabel = new Label { Position = new Vector2(8, 56), Visible = false };
        gaveUpLayer.AddChild(_gaveUpLabel);
        if (IsIsolated())
        {
            _graphicsWritable = false;
            ApplyGraphics(Config.IsolatedPreset, announce: false);
            return;
        }

        var load = GraphicsSettingsStore.Load(_graphicsPath);
        foreach (var w in load.Warnings) GD.PushWarning($"グラフィック設定: {w}");
        switch (load.Status)
        {
            case GraphicsSettingsLoadStatus.Unreadable:
                if (load.BackupPath != null)
                {
                    GD.PushWarning($"グラフィック設定を読めないため既定値で起動する。元のファイルは {load.BackupPath} に退避した。");
                }
                else
                {
                    _graphicsWritable = false;
                    GD.PushWarning("グラフィック設定を読めず、退避もできなかった。既定値で起動し、このセッションでは設定を保存しない。");
                }
                break;
            case GraphicsSettingsLoadStatus.ValueRejected:
                GD.PushWarning("グラフィック設定の値が使えないため既定値で起動する。");
                break;
        }
        ApplyGraphics(load.Preset, announce: true);
    }

    /// <summary>プリセットをチャンク管理・Viewport・太陽へ当てる。announce なら HUD に 3 秒出す。</summary>
    private void ApplyGraphics(GraphicsPresetId id, bool announce)
    {
        _graphics = id;
        var preset = GraphicsPresets.Get(id);
        _manager.LoadRadius = preset.ViewDistanceChunks;
        MaxRebuildPerFrame = preset.MaxRebuildPerFrame;
        MaxGeneratePerFrame = preset.MaxGeneratePerFrame;
        GraphicsApplier.Apply(preset, GetViewport(), GetNodeOrNull<DirectionalLight3D>("Sun"), _environment);
        if (announce) _hud?.ShowMessage($"グラフィック: {id}");
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F4 })
        {
            ToggleArtEditor();
            GetViewport().SetInputAsHandled();
            return;
        }
        // エディタが開いている間はグラフィック切替を無視する
        if (_artScreen.IsOpen) return;
        if (@event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.F2 }) return;
        ApplyGraphics(GraphicsPresets.Next(_graphics), announce: true);
        if (!_graphicsWritable) return;
        try { GraphicsSettingsStore.Save(_graphicsPath, _graphics); }
        catch (System.IO.IOException e) { GD.PushWarning($"グラフィック設定の保存に失敗した: {e.Message}"); }
        catch (System.UnauthorizedAccessException e) { GD.PushWarning($"グラフィック設定の保存に失敗した: {e.Message}"); }
    }

    /// <summary>確認用の起動か。Config.Isolated のとき。</summary>
    private bool IsIsolated() => Config.Isolated;

    public override void _Process(double delta)
    {
        _ticks.Advance(delta);
        _saveTimer += delta;
        if (_saveTimer >= _saveIntervalSeconds)
        {
            _saveTimer = 0;
            SaveAll(MaxChunksPerPeriodicSave);
        }

        var p = _player.GlobalPosition;
        var center = ChunkPos.FromWorld(new WorldPos(Mathf.FloorToInt(p.X), Mathf.FloorToInt(p.Y), Mathf.FloorToInt(p.Z)));
        var unloadFailed = _manager.Update(center, MaxGeneratePerFrame);
        ReportUnloadSaveFailures(unloadFailed);
        // 読込時の警告（破損ファイル・未登録ブロック）を表示する（R40）
        foreach (var w in _generator.DrainWarnings()) GD.PushWarning(w);

        RefreshHiddenCells();

        int rebuilt = 0;
        foreach (var chunk in _world.LoadedChunks)
        {
            if (rebuilt >= MaxRebuildPerFrame) break;
            if (!chunk.MeshDirty) continue;

            if (!_nodes.TryGetValue(chunk.Pos, out var node))
            {
                node = new ChunkNode();
                AddChild(node); // 原点のまま（頂点がワールド座標のため）
                _nodes[chunk.Pos] = node;
            }
            node.Rebuild(_world, chunk.Pos, _registry, _animatedBlockIds, _hiddenCells);
            chunk.MeshDirty = false;
            rebuilt++;
        }

        SyncAnimatedBlocks();
        SyncMotionSlides();
    }

    /// <summary>移動記録の増減を見て _hiddenCells を作り直し、増減した記録の From と To のチャンクを作り直し対象にする。</summary>
    private void RefreshHiddenCells()
    {
        if (_engine.Motions.Version == _motionVersion) return;
        _motionVersion = _engine.Motions.Version;

        var current = new HashSet<MotionRecord>(_engine.Motions.Records);
        _hiddenCells.Clear();
        foreach (var r in current)
        {
            if (!_animatedBlockIds.Contains(r.BlockId)) _hiddenCells.Add(r.To);
            if (!_knownMotions.Contains(r)) MarkMotionChunksDirty(r);
        }
        foreach (var r in _knownMotions)
            if (!current.Contains(r)) MarkMotionChunksDirty(r);
        _knownMotions = current;
    }

    private void MarkMotionChunksDirty(MotionRecord r)
    {
        _world.MarkCellMeshDirty(r.From);
        _world.MarkCellMeshDirty(r.To);
    }

    /// <summary>各記録の滑らせ量（Core の SlideOffset）を、描画ノードの Slide に反映する。</summary>
    private void SyncMotionSlides()
    {
        var tick = _engine.TickCount; // 記録の期限と同じ Core のティック（_engine）。端数は _ticks と同じ RunTick で進むので位相が一致する。
        var fraction = _ticks.Fraction; // 次のティックまでの端数で滑らかに補間する
        var live = new HashSet<MotionRecord>();
        var slidNow = new HashSet<WorldPos>();
        foreach (var r in _engine.Motions.Records)
        {
            live.Add(r);
            var o = r.SlideOffset(r.Progress(tick, fraction) * r.Ticks);
            var slide = new Vector3(o.X, o.Y, o.Z);

            if (_animatedBlockIds.Contains(r.BlockId))
            {
                if (_animatedNodes.TryGetValue(r.To, out var an))
                {
                    an.Slide = slide;
                    slidNow.Add(r.To);
                }
                continue;
            }
            if (!_motionNodes.TryGetValue(r, out var node))
            {
                node = new AnimatedBlockNode();
                AddChild(node);
                var def = _registry.Get(r.BlockId);
                var parts = def.Shape is { } shape ? ShapeResolver.StaticParts(shape) : Array.Empty<Box>();
                node.Setup(r.To, def.Color, parts, _world.GetFacing(r.To) ?? Facing.North);
                _motionNodes[r] = node;
            }
            node.Slide = slide;
        }

        foreach (var pos in _slidAnimated)
            if (!slidNow.Contains(pos) && _animatedNodes.TryGetValue(pos, out var n)) n.Slide = Vector3.Zero;
        _slidAnimated.Clear();
        _slidAnimated.UnionWith(slidNow);

        List<MotionRecord>? gone = null;
        foreach (var r in _motionNodes.Keys) if (!live.Contains(r) && r.CanReleaseSlideNode(_world)) (gone ??= new()).Add(r);
        if (gone is not null)
            foreach (var r in gone)
            {
                _motionNodes[r].QueueFree();
                _motionNodes.Remove(r);
            }
    }

    /// <summary>解放されるチャンクに関わる一時ノードを片付ける。</summary>
    private void ReleaseMotionNodes(ChunkPos chunkPos)
    {
        var gone = new List<MotionRecord>();
        foreach (var r in _motionNodes.Keys)
            if (r.From.Chunk == chunkPos || r.To.Chunk == chunkPos) gone.Add(r);
        foreach (var r in gone)
        {
            _motionNodes[r].QueueFree();
            _motionNodes.Remove(r);
        }
    }

    /// <summary>解放されるチャンクの位置を有効集合から外し、その AnimatedBlockNode を解放する。</summary>
    private void ReleaseAnimatedBlocks(ChunkPos chunkPos)
    {
        var gone = new List<WorldPos>();
        foreach (var pos in _active.Positions) if (pos.Chunk == chunkPos) gone.Add(pos);
        foreach (var pos in _animatedNodes.Keys) if (pos.Chunk == chunkPos && !gone.Contains(pos)) gone.Add(pos);
        foreach (var pos in gone)
        {
            _active.Remove(pos);
            if (_animatedNodes.Remove(pos, out var n)) n.QueueFree();
        }
    }

    /// <summary>有効な位置ごとに AnimatedBlockNode を用意し、状態に応じたアニメーションへ切り替える。</summary>
    private void SyncAnimatedBlocks()
    {
        foreach (var pos in _active.Positions)
        {
            // メッシュから外したブロックは、必ずノードで描く
            if (!_animatedBlockIds.Contains(_world.GetBlock(pos))) continue;
            if (!_animatedNodes.TryGetValue(pos, out var node))
            {
                node = new AnimatedBlockNode();
                AddChild(node);
                var def = _registry.Get(_world.GetBlock(pos));
                var parts = def.Shape is { } shape ? ShapeResolver.StaticParts(shape) : Array.Empty<Box>();
                node.Setup(pos, def.Color, parts, _world.GetFacing(pos) ?? Facing.North);
                _animatedNodes[pos] = node;
            }
            // アニメーションの無い状態では Play せず、ノードは最後の姿勢を保つ（未再生なら単位姿勢）
            if (_engine.CurrentPlayback(pos) is { } playback && _animations.TryGet(playback.AnimationId, out var anim))
                node.Play(anim, playback.StartSeconds);
        }

        // 集合から外れた位置のノードを片付ける
        List<WorldPos>? stale = null;
        foreach (var pos in _animatedNodes.Keys)
            if (!_active.Contains(pos)) (stale ??= new()).Add(pos);
        if (stale is null) return;
        foreach (var pos in stale)
        {
            _animatedNodes[pos].QueueFree();
            _animatedNodes.Remove(pos);
        }
    }

    public override void _Notification(int what)
    {
        // ウィンドウを閉じる要求で1回だけ全件保存する
        if (what == NotificationWMCloseRequest && !_exitSaved)
        {
            _exitSaved = true;
            _artSession?.Close();
            SaveAll(int.MaxValue, retryGaveUp: true);
        }
    }

    /// <summary>
    /// 解放前の保存に失敗したチャンクを警告する。チャンクは読み込まれたまま残り、毎フレーム再試行されるため、
    /// 新たに失敗したチャンクだけを警告し、成功または再読込で一覧から消えたものは忘れる。
    /// </summary>
    private void ReportUnloadSaveFailures(IReadOnlyList<ChunkPos> failed)
    {
        var current = new HashSet<ChunkPos>(failed);
        foreach (var pos in current)
            if (_unloadSaveFailed.Add(pos))
                GD.PushWarning($"チャンク {pos} を解放前に保存できなかった。データを失わないよう読込を続け、再試行する。");
        _unloadSaveFailed.IntersectWith(current);
    }

    /// <summary>諦めた保存の件数を画面に出す。0 のときは隠す。</summary>
    private void UpdateGaveUpLabel()
    {
        if (_gaveUpLabel is null) return;
        int n = _autosave.GaveUpCount;
        _gaveUpLabel.Visible = n > 0;
        if (n > 0) _gaveUpLabel.Text = AutosaveRunner.GaveUpStatusText(n);
    }

    /// <summary>ダーティなチャンクとワールド情報を保存する。失敗してもゲームは続行し、ログに残す。</summary>
    private void SaveAll(int maxChunks, bool retryGaveUp = false)
    {
        var result = _autosave.Run(_world, _save, _registry, maxChunks, retryGaveUp);
        // retryGaveUp は終了時の全件保存にだけ使う。終了後は再試行されないので、その旨を書く。
        foreach (var pos in result.Failed) GD.PushWarning(retryGaveUp
            ? $"チャンク {pos} の保存に失敗した。終了後は再試行されないため、この変更は失われる可能性がある。"
            : $"チャンク {pos} の保存に失敗した。次回再試行する。");
        foreach (var pos in result.GaveUp) GD.PushWarning($"チャンク {pos} の保存を諦めた（連続失敗の上限）。ディスクの空きを確認してほしい。");
        // 保存の失敗は画面にも出す（ログだけでは気づけないため）
        if (result.Message != null) _hud?.ShowMessage(result.Message, 5.0);
        UpdateGaveUpLabel();
        if (!_worldInfoWritable) return;
        try
        {
            var p = _player.GlobalPosition;
            var info = new WorldInfo(_seed, p.X, p.Y, p.Z, _ticks.TickCount, _worldGenerator) { GeneratorRawJson = _worldGeneratorRaw };
            // チャンクの保存に失敗があれば world.json は書かず、前の状態を残す（#167）
            var saved = WorldInfoStore.SaveAfterChunks(_worldInfoPath, info, result, _autosave.GaveUpCount);
            if (!saved.Ok) GD.PushWarning($"ワールド情報の保存に失敗した: {saved.Error}");
        }
        catch (System.IO.IOException e) { GD.PushWarning($"ワールド情報の保存に失敗した: {e.Message}"); }
        catch (System.UnauthorizedAccessException e) { GD.PushWarning($"ワールド情報の保存に失敗した: {e.Message}"); }
    }
}
