using System.Collections.Generic;
using System.Linq;
using Godot;
using SandBox.Core;
using SandBox.Core.Art;

namespace SandBox.GodotLayer;

/// <summary>ワールドを作り、チャンクの読み込み・解放とメッシュ更新を毎フレーム進める。</summary>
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
    /// <summary>起動を中止した。_world と _player は無いので、以後は触らない（#366）。</summary>
    private bool _startRefused;
    private ChunkManager _manager = null!;
    private PlayerController _player = null!;
    // 読んだ world.json の飛行中か（#534）。欄が無い古いファイルは歩行
    private bool _startFlying;
    /// <summary>操作者の状態（持ち物を含む）。起動時に world.json の Inventory を渡し、保存時にもここから持ち物を書く（消えないように）。</summary>
    private PlayerState? _playerState;
    // 昼夜の時刻（世界の値）。world.json の WorldTime で保存・復元し、ゲームの 1 tick ごとに進める
    private DayCycle _dayCycle = new();
    // 保存に使う、有限な最後のプレイヤー座標（#191）
    private Vector3 _lastFinitePlayer;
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
    /// <summary>断面ビュー（表示のみ）。切替は PlayerController が行い、ここでは段が変わったときにメッシュを作り直す。</summary>
    private readonly CutView _cut = new();
    private int _cutVersion;
    /// <summary>メッシャーに渡す隠すマス（移動中のブロック ＋ 断面より上）。_player の準備で作る。</summary>
    private CutHiddenCells _cutCells = null!;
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
    /// <summary>定期保存の失敗を画面に出すかの決まり。同じ失敗の文は初回だけ出す（#228）。</summary>
    private readonly SaveFailureNotice _saveNotice = new();
    /// <summary>
    /// 警告の画面への出し方（#83、#228）。HUD が無い時期（MOD の読み込みなど）の警告は溜めておき、HUD ができたら出す。
    /// 同じ文は画面に一度だけ出す。ログ（GD.PushWarning）は毎回出す。
    /// </summary>
    private readonly HudWarnings _warnings = new();
    /// <summary>ブロックの atlas（Gain 前の RGBA）。アイテムバーの枠の絵を作るのに使う（#263）。</summary>
    private byte[]? _atlasRgba;
    /// <summary>定期保存の最後の文（保存の結果の文）の画面表示。world.json の失敗の文も、変わったときだけ出す（#228）。</summary>
    private readonly SaveFailureNotice _finalNotice = new();
    private PersistentWorldGenerator _generator = null!;
    private string _worldInfoPath = "";
    // 起動時の world.json の読み込み結果。定期保存で書いてよいかは WorldInfoStore.SaveIfAllowed が決める（#160）
    private WorldInfoLoadStatus _worldInfoLoadStatus;
    // 容器の中身（chests.json）の保存先と、書いてよいか。読めなかった場合は書かない（中身を上書きしないため）
    private string _containersPath = "";
    private bool _containersWritable;
    /// <summary>解放前の保存に失敗して読み込みを続けているチャンク。同じ警告を毎フレーム出さないために使う。</summary>
    private readonly HashSet<ChunkPos> _unloadSaveFailed = new();
    private long _seed;
    private string? _worldGenerator;
    /// <summary>読んだ "Generator" が文字列でなかったときの JSON 原文。保存時にそのまま書き戻す。</summary>
    private string? _worldGeneratorRaw;
    /// <summary>world.json の生成定義の指紋。保存のたびに書き戻す（設計 §5.2）。</summary>
    private string? _worldGeneratorFingerprint;
    private double _saveTimer;
    /// <summary>直前の保存でダーティなチャンクが残ったか。残ったら次の定期保存は全件にする（#198）。</summary>
    private bool _savePending;
    private bool _exitSaved;
    private GraphicsPresetId _graphics = GraphicsPresets.Default;
    private string _graphicsPath = "";
    /// <summary>graphics.json へ書いてよいか。確認用の起動、または読めない設定を退避できなかった場合は false。</summary>
    private bool _graphicsWritable = true;
    private GraphicsHud? _hud;
    private PauseMenu _pauseMenu = null!;
    /// <summary>諦めた保存の件数を出し続ける行。件数が 0 になるまで消さない。</summary>
    private Label? _gaveUpLabel;
    private Godot.Environment _environment = null!;
    /// <summary>アートエディタのキャンバス。F4 で閉じても保持し、開き直すと続きから描ける。</summary>
    private ArtEditorSession? _artSession;
    private ArtEditorScreen _artScreen = null!;
    /// <summary>未保存の絵があるまま閉じようとしたときの警告（Issue #189）。</summary>
    private Label? _artUnsavedLabel;

    /// <summary>起動設定。AddChild の前に設定する。既定は通常起動と同じ。</summary>
    public GameConfig Config { get; set; } = new();

    // 開発用の後付け（GameConfig.OnReady）が使う、実行中の内部への読み取り口
    public World World => _world;
    public BlockRegistry Registry => _registry;
    public BehaviorEngine Engine => _engine;
    public RandomTickEngine RandomTicks { get; private set; } = null!;
    public PlayerController Player => _player;

    /// <summary><see cref="WorldGeneratorNames.Resolve"/> が返す名前に対応する生成器を作る。</summary>
    private IWorldGenerator? CreateGenerator(string name, LoadReport report, WorldGenRegistry worldGen) => name switch
    {
        WorldGeneratorNames.Flat => FlatTerrainGenerator.TryCreate(_registry, SurfaceY,
            worldGen.TryGet(TerrainOneBuilder.WorldGenId, out var wg) ? wg.Surface : null,
            worldGen.TryGet(TerrainOneBuilder.WorldGenId, out var wg2) ? wg2.FlatSubstitutes : null, report, out var flat) ? flat : null,
        _ => throw new System.InvalidOperationException($"生成器「{name}」の作り方が未登録。"),
    };

    /// <summary>terrain-1 / terrain-2 の生成器・指紋・開始位置を作る。必要な定義が無ければ理由を出して null。</summary>
    private TerrainOneStart? CreateTerrainOne(ModLoader loader, string version)
    {
        var warnings = new List<string>();
        try
        {
            var start = TerrainOneStart.Create(_registry, loader.Biomes, loader.WorldGen, loader.Ores, _seed, _worldGeneratorFingerprint, warnings, version);
            foreach (var w in warnings) Warn(w);
            return start;
        }
        catch (System.Exception e) when (e is System.InvalidOperationException or System.ArgumentException)
        {
            GD.PushError(e.Message);
            return null;
        }
    }

    public override void _Ready()
    {
        // 捕まらなかった例外は log に残してから、そのまま投げ直す（Issue #322）
        try
        {
            ReadyBody();
        }
        catch (System.Exception e)
        {
            GameLog.RecordUnhandled("_Ready", e);
            throw;
        }
    }

    /// <summary>mods と絵を置くフォルダ（出力版では実行ファイルの横。Core の ContentRoot）。</summary>
    private static string ContentRootDir() => ContentRoot.Resolve(
        !OS.HasFeature("editor"), OS.GetName() == "macOS", OS.GetExecutablePath(), ProjectSettings.GlobalizePath("res://"));

    private void ReadyBody()
    {
        _registry = new BlockRegistry();

        // 最初に mod を読む（ブロック・アイテム・行動定義・アニメーション）。地形生成はここで登録された ID を使う
        var report = new LoadReport();
        var behaviors = new BehaviorRegistry();
        var structures = new StructureLibrary();
        var loader = new ModLoader(_registry, _items, report, behaviors, _animations, structures);
        loader.LoadMods(Config.ModsDir is { Length: > 0 } modsDir
                ? modsDir // 検査用: エンジン部分（mods/base）だけで動かすときなどに差し替える
                : System.IO.Path.Combine(ContentRootDir(), "mods"));
        // mod の絵（art:）を載せた atlas で材質を作る
        var arts = ArtTileLoader.Load(_registry.ArtTextureNames, loader.ArtTexturePaths, Warn);
        // 未加工の atlas は、アイテムバーの枠に出すブロックの絵にも使う（#263）
        _atlasRgba = TextureAtlasLayout.BuildRgba(arts);
        ChunkNode.Configure(BlockMaterialFactory.Create(AtlasTextureBuilder.FromRgba(_atlasRgba, arts.Count)));
        // 水の材質（波と色の定数は Core から uniform で渡す）
        ChunkNode.ConfigureWater(WaterMaterialFactory.Create());
        // 開発用の起動（DevKit の起動口）ではプレイヤーのテンプレートを読まず、保存もしない
        StructureStore? structureStore = null;
        if (!IsIsolated())
        {
            structureStore = new StructureStore(ProjectSettings.GlobalizePath("user://structures"));
            structures.RefreshPlayer(structureStore, _registry, report);
        }
        foreach (var w in report.Warnings) Warn(w);
        for (int id = 0; id < _registry.Count; id++)
        {
            var def = _registry.Get((ushort)id);
            if (def.Behavior is { } bh && behaviors.TryGet(bh, out var bd)) _behaviorByBlock[(ushort)id] = bd;
        }

        // 世界と絵の保存先はここで一度だけ決める（隔離モードでは退避先も含めて一時フォルダ）
        var saveRoots = IsolatedSaveRoots.Resolve(IsIsolated(), Config.SaveRootDir, new SaveRoots(
            World: Config.SaveRootDir ?? ProjectSettings.GlobalizePath("user://"),
            Art: string.IsNullOrWhiteSpace(Config.ArtRootDir) ? ContentRootDir() : Config.ArtRootDir,
            Fallback: ProjectSettings.GlobalizePath("user://art")),
            explicitArtDir: Config.ArtRootDir);
        var saveDir = System.IO.Path.Combine(saveRoots.World, "world");
        _save = new WorldSaveService(saveDir);
        // 終了時の保存に失敗したら閉じずに残して画面に出す（_Notification で終了する）
        GetTree().AutoAcceptQuit = false;
        _worldInfoPath = System.IO.Path.Combine(saveDir, "world.json");
        _saveIntervalSeconds = AutosaveSettings.LoadIntervalSeconds(System.IO.Path.Combine(saveDir, "autosave.json"));

        // 保存済みワールド情報があれば復元する。無ければ新規作成して直ちに保存する。
        // 読めない場合は退避済みのファイルを残し、起動時には書かずに既定値をメモリ上だけで使う（R39）
        var load = WorldInfoStore.Load(_worldInfoPath);
        _worldInfoLoadStatus = load.Status;
        // 読めないワールドでは必ず理由が入り、チャンクの保存（定期・終了時・解放前）がすべて止まる（設計 §5.1）
        _save.SaveRefusedReason = load.ChunkSaveRefusedReason;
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
                _worldGeneratorFingerprint = info.GeneratorFingerprint;
                foreach (var w in load.Warnings) Warn(w);
                playerStart = new Vector3((float)info.PlayerX, (float)info.PlayerY, (float)info.PlayerZ);
                startTick = info.TickCount;
                _startFlying = info.Flying == true;
                _dayCycle = new DayCycle(info.WorldTime);
                break;
            case WorldInfoLoadStatus.Missing:
                foreach (var w in load.Warnings) Warn(w);
                break;
            case WorldInfoLoadStatus.Unreadable:
                // 復旧待ち。ワールド情報もチャンクも保存しない（#160、#396、設計 §5.1）。同じ案内を UpdateGaveUpLabel が画面に出し続ける
                Warn($"{load.ChunkSaveRefusedReason}\n理由: {load.Error}");
                break;
        }

        // 新しいワールドの地形生成器（初期地点の保存に使う）。terrain-1 / terrain-2 のときだけ入る
        SpawnPoint? newWorldSpawn = null;
        // 開発用の上書き（Config）が無ければ、読み込み結果から生成器を選ぶ（新しいワールドは terrain-2。名前なし・未知は flat）
        var baseGenerator = Config.WorldGeneratorFactory?.Invoke(_registry);
        if (baseGenerator is null)
        {
            var name = WorldGenSelection.Choose(load);
            if (name is WorldGenSelection.Terrain1 or WorldGenSelection.Terrain2)
            {
                if (CreateTerrainOne(loader, name) is { } terrain)
                {
                    baseGenerator = terrain.Generator;
                    _worldGeneratorFingerprint = terrain.Fingerprint;
                    if (load.Status == WorldInfoLoadStatus.Missing)
                    {
                        newWorldSpawn = terrain.Spawn;
                        _worldGenerator = name;
                        // 目の高さは、flat の開始位置（地表の 4 上）と同じにする
                        playerStart = new Vector3(terrain.Spawn.X + 0.5f, terrain.Spawn.Y + 3, terrain.Spawn.Z + 0.5f);
                    }
                }
            }
            else
            {
                baseGenerator = CreateGenerator(name, report, loader.WorldGen);
            }
        }
        if (baseGenerator is null)
        {
            // 必須ブロックが欠けて地形を作れない。欠けた理由は上の警告に出ているので、ここでは起動を止めるだけにする（例外で落とさない）
            GD.PushError("地形を作れないため起動を中止する。本体 mod（mods/base）の読み込みを確認してほしい。");
            _startRefused = true;
            GetTree().Quit();
            return;
        }
        // 新しいワールドは、生成器と開始位置が決まってから最初の world.json を書く（設計 §5.3）
        if (load.Status == WorldInfoLoadStatus.Missing)
        {
            try
            {
                // 出発点（SpawnFinder の結果）を SpawnX/Y/Z に保存する。地形が無い（開発用の上書き）ときは保存しない
                var created = newWorldSpawn is { } spawn
                    ? WorldInfoStore.Save(_worldInfoPath, WorldInfo.ForNewWorld(spawn, _seed, playerStart.X, playerStart.Y, playerStart.Z,
                        _worldGenerator, _worldGeneratorFingerprint))
                    : WorldInfoStore.Save(_worldInfoPath, new WorldInfo(_seed, playerStart.X, playerStart.Y, playerStart.Z, 0,
                        _worldGenerator, GeneratorFingerprint: _worldGeneratorFingerprint));
                if (!created.Ok) Warn(FailureText.Describe("ワールド情報の保存に失敗した", created.Error, _worldInfoPath));
            }
            catch (System.IO.IOException e) { Warn(FailureText.Describe("ワールド情報の保存に失敗した", e, _worldInfoPath)); }
            catch (System.UnauthorizedAccessException e) { Warn(FailureText.Describe("ワールド情報の保存に失敗した", e, _worldInfoPath)); }
        }
        _generator = new PersistentWorldGenerator(_save, _registry, baseGenerator);
        _world = new World(_registry);
        // 世界の底（y=0）は壊せない・動かせない（#bb37b2d の Core 側の保護を、すべての世界で有効にする）
        _world.ProtectFloor = true;
        // Undo の履歴はメモリだけに持つ（保存はしない）
        _world.Journal = new UndoJournal();
        // チャンクを 1 つも追加する前に動きを結び付ける。以後に追加されるチャンクは AddChunk 経由で登録される
        _world.BindBehaviors(_behaviorByBlock, _active);
        // 容器の中身は world 単位の chests.json（チャンク形式には入れない。#69）。読めなければ書かない
        _containersPath = System.IO.Path.Combine(saveDir, ContainerFile.FileName);
        var containers = ContainerFile.Load(_containersPath);
        _world.Containers = containers.Store;
        _containersWritable = ContainerFile.WritableWith(containers, load.Status);
        if (containers.Warning is { } containersWarning) Warn(containersWarning);
        // 解放前に編集済みチャンクを保存する（R36）
        _manager = new ChunkManager(_world, _generator, _seed, save: _save, registry: _registry);
        _manager.OnSaveWarning += w => Warn(w);
        _manager.OnSaveFailed += (pos, e) => Warn(FailureText.Describe($"チャンク {pos} の保存に失敗した", e, _save.FilePathOf(pos)));
        _manager.OnGenerateFailed += (pos, e) =>
            Warn($"チャンク ({pos.CX}, {pos.CZ}) の地形を生成できなかったため、空にした。ここに置いたブロックは保存され、次回以降の読み込みでも空の地形とともに残る: {e.Message}");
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
        _engine = new BehaviorEngine(_world, _behaviorByBlock, _active, _seed, _items, loader.Recipes);
        _ticks = new TickScheduler(_world, _registry, startTick: startTick, engine: _engine,
            randomTicks: RandomTicks = new RandomTickEngine(_world, _registry, new System.Random()));

        SetupGraphics();

        _player = GetNode<PlayerController>("Player");
        _player.Position = playerStart;
        _player.Flying = _startFlying;
        // 有限な最後の座標（#191）。保存時に NaN や無限大が来ても、この値を書く
        _lastFinitePlayer = playerStart;
        // 新しい世界は、水平の視点だと 8 マス先の地面に届かないので、30 度下を向いて始める（#287）
        if (load.Status == WorldInfoLoadStatus.Missing) _player.SetLook(0, -30);
        // places_block を持つアイテムが置くブロックを、数字キー 1 で切り替えられるようにする
        var placeable = ItemBarSlots.FromItems(Enumerable.Range(0, _items.Count).Select(i => _items.Get((ushort)i).PlacesBlock));
        // 操作者（持ち物の has / take / give の対象）。世界の開始位置をリスポーン地点にし、保存済みの持ち物を渡す（#394）
        // リスポーン地点は world.json の SpawnX/Y/Z（保存されていれば）、無ければ開始位置（旧ワールド）
        var startTile = new WorldPos(Mathf.FloorToInt(playerStart.X), Mathf.FloorToInt(playerStart.Y), Mathf.FloorToInt(playerStart.Z));
        _playerState = new PlayerState(startTile, load.Info?.Inventory, statDefs: loader.Stats, savedStats: load.Info?.Stats, health: load.Info?.Health, hunger: load.Info?.Hunger, respawnCountdown: load.Info?.RespawnCountdown);
        if (load.Info?.Spawn is { } savedSpawn) _playerState.RespawnPosition = savedSpawn;
        // 復帰地点が固体の中なら、立てる場所へ移してから復帰する（#492）。チャンクが未読み込みなら復帰地点をそのまま使う
        _playerState.RespawnResolver = p => RespawnSpot.Resolve(_world, p);
        var initialBlock = loader.WorldGen.TryGet(TerrainOneBuilder.WorldGenId, out var defaultWg) ? defaultWg.Stone : null;
        _player.SetWarningSink(Warn);
        _player.SetAnimations(_animations);
        _player.Setup(_world, _registry, _items, _engine, placeable, _playerState, initialBlock);
        // 画面下のアイテムバー: 先頭 9 件を枠にし、選んでいる枠を強調する
        _hud?.SetItemBar(ItemBarSlots.Visible(placeable).Select(id => (_registry.Get(id).Name, ItemBarIcon(_registry.Get(id)))).ToList(), () => _player.SelectedSlotIndex);
        // _hud は SetupGraphics の後に作られる（確認用の起動でも作る）
        _player.SetupStructures(structures, structureStore, _registry, msg => _hud?.ShowMessage(msg));
        _player.SetCutView(_cut);
        _cutCells = new CutHiddenCells(_cut, _hiddenCells);
        _player.SetPlacementHint(text => _hud?.SetHintLine(text));
        _player.SetSelectionHint(text => _hud?.SetSelectionLine(text));

        _artSession = new ArtEditorSession();
        _artScreen = new ArtEditorScreen();
        AddChild(_artScreen);
        _artScreen.Setup(_artSession, saveRoots);

        Config.OnReady?.Invoke(this);
    }

    /// <summary>
    /// 警告の出口。ログに出し（毎回）、画面にも出す（同じ文は一度だけ。HUD が無ければ溜めて後で出す）。
    /// Main と PlayerController・ArtTileLoader の警告はすべてここを通す（#83）。
    /// </summary>
    private void Warn(string text)
    {
        GD.PushWarning(text);
        _warnings.Add(text);
        ShowPendingWarnings();
    }

    private void ReportInternalError(string text)
    {
        GD.PushError(text);
        _warnings.Add(text);
        ShowPendingWarnings();
    }

    /// <summary>アイテムバーの枠に出すブロックの絵。作れなければ警告して null（枠は絵を出さない）。</summary>
    private Texture2D? ItemBarIcon(BlockDefinition def)
    {
        if (_atlasRgba is null) return null;
        try
        {
            return BlockIconTexture.Create(BlockIcon.Rgba(_atlasRgba, def, _registry.ArtTextureNames));
        }
        catch (ArgumentException e)
        {
            Warn($"{def.Name} の絵をアイテムバーに出せない（{e.Message}）");
            return null;
        }
    }

    /// <summary>
    /// 溜めた警告を HUD に出す。HUD がまだ無ければ何もしない（溜めたまま）。
    /// 起動の読み込みの間は消さず、読み込みが終わってから 15 秒数える（HudWarnings の決まり。#228）。
    /// </summary>
    private void ShowPendingWarnings()
    {
        if (_hud is null) return;
        if (_warnings.TakeScreen() is { } screen) _hud.ShowMessage(screen.Text, screen.Seconds);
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
            // 開き直したら、閉じる前の未保存の警告は消す（警告は次の閉じる要求で改めて出す）
            _artSession?.ResetDiscardWarning();
            if (_artUnsavedLabel is not null) _artUnsavedLabel.Visible = false;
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
        // Esc のポーズのメニュー（再開・終了）。時間と移動を止める（#513）。表示は ProcessBody が PlayerController の状態に合わせる
        _pauseMenu = new PauseMenu();
        AddChild(_pauseMenu);
        _pauseMenu.ResumeRequested += () => _player.Resume();
        _pauseMenu.QuitRequested += RequestClose;
        // HUD ができる前に出た警告（MOD の読み込みなど）を、ここで画面に出す（#83）。先頭 3 件と残りの件数（HudWarnings）
        ShowPendingWarnings();
        // 諦めた保存の件数は一時表示（ShowMessage）と違い、0 になるまで出し続ける
        // 警告はポーズの暗い幕（Layer 20）より前に出す。後ろだと薄くなって読めない（#513）
        var gaveUpLayer = new CanvasLayer { Layer = 21 };
        AddChild(gaveUpLayer);
        _gaveUpLabel = new Label { Position = new Vector2(8, 56), Visible = false };
        gaveUpLayer.AddChild(_gaveUpLabel);
        UpdateGaveUpLabel();
        _artUnsavedLabel = new Label { Position = new Vector2(8, 80), Visible = false };
        gaveUpLayer.AddChild(_artUnsavedLabel);
        if (IsIsolated())
        {
            _graphicsWritable = false;
            ApplyGraphics(Config.IsolatedPreset, announce: false);
            return;
        }

        var load = GraphicsSettingsStore.Load(_graphicsPath);
        foreach (var w in load.Warnings) Warn($"グラフィック設定: {w}");
        switch (load.Status)
        {
            case GraphicsSettingsLoadStatus.Unreadable:
                if (load.BackupPath != null)
                {
                    Warn($"グラフィック設定を読めないため既定値で起動する。元のファイルは {load.BackupPath} に退避した。");
                }
                else
                {
                    _graphicsWritable = false;
                    Warn("グラフィック設定を読めず、退避もできなかった。既定値で起動し、このセッションでは設定を保存しない。");
                }
                break;
            case GraphicsSettingsLoadStatus.ValueRejected:
                Warn("グラフィック設定の値が使えないため既定値で起動する。");
                break;
            case GraphicsSettingsLoadStatus.ReadFailed:
                // ファイルは残っている。既存のファイルは保存で上書きしないので、このセッションでは保存しない
                _graphicsWritable = false;
                Warn("グラフィック設定を読めなかったため既定値で起動する。ファイルは残し、このセッションでは設定を保存しない。");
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
        if (_startRefused) return;
        // ポーズ中は、F4（エディタ）・F2（描画）を受けない。Esc は PlayerController が受ける（#513）
        if (_player.Paused) return;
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
        catch (System.IO.IOException e) { Warn($"グラフィック設定の保存に失敗した: {e.Message}"); }
        catch (System.UnauthorizedAccessException e) { Warn($"グラフィック設定の保存に失敗した: {e.Message}"); }
    }

    /// <summary>確認用の起動か。Config.Isolated のとき。</summary>
    private bool IsIsolated() => Config.Isolated;

    public override void _Process(double delta)
    {
        // 捕まらなかった例外は log に残してから、そのまま投げ直す（Issue #322）
        try
        {
            ProcessBody(delta);
        }
        catch (System.Exception e)
        {
            GameLog.RecordUnhandled("_Process", e);
            throw;
        }
    }

    private void ProcessBody(double delta)
    {
        if (_startRefused) return;
        _pauseMenu.Show(_player.Paused);
        // 保存などで警告が無効になったら、表示も消す（Issue #189）
        if (_artUnsavedLabel is { Visible: true } && _artSession?.IsDiscardWarned(ArtDiscardAction.Close) != true)
            _artUnsavedLabel.Visible = false;
        // アートエディタを開いている間と、ポーズのメニューの間は、時間・空腹・復帰・日の進み・モブ・液体を止める（#495, #513）。
        // 保存（下の定期保存と地形の管理）は続けるので、データは失われない。止めた間の時間は溜めない。
        if (!_artScreen.IsOpen && !_player.TimeStopped)
        {
            var ticksBefore = _ticks.TickCount;
            _ticks.Advance(delta);
            foreach (var w in _engine.DrainWarnings()) Warn(w);
            // 今フレームで進んだ分の tick ごとに、数値の変化と死亡後の復帰カウントを 1 回ずつ進める
            for (var t = ticksBefore; t < _ticks.TickCount; t++)
            {
                _playerState?.AdvanceStatTicks(1);
                _playerState?.TickRespawn();
                _dayCycle.Advance(1);
            }
        }
        if (_playerState != null) _hud?.SetStatLine(StatText.Line(_playerState));
        _saveTimer = FiniteCoordinate.AddElapsed(_saveTimer, delta);
        if (_saveTimer >= _saveIntervalSeconds)
        {
            _saveTimer = 0;
            SaveAll(_savePending ? int.MaxValue : MaxChunksPerPeriodicSave);
        }

        var p = _player.GlobalPosition;
        var center = ChunkPos.FromWorld(new WorldPos(Mathf.FloorToInt(p.X), Mathf.FloorToInt(p.Y), Mathf.FloorToInt(p.Z)));
        var unloadFailed = _manager.Update(center, MaxGeneratePerFrame);
        ReportUnloadSaveFailures(unloadFailed);
        // 読み込み時の警告（破損ファイル・未登録ブロック）を表示する（R40）
        foreach (var w in _generator.DrainWarnings()) Warn(w);

        RefreshHiddenCells();

        // 断面の段が変わったら、全チャンクを作り直す（表示だけの変更。データや保存は変えない）
        if (_cut.Version != _cutVersion)
        {
            _cutVersion = _cut.Version;
            foreach (var loaded in _world.LoadedChunks) loaded.MeshDirty = true;
        }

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
            // メッシュ化の警告も読み込みの警告と同じ一覧に入れる（次のフレームの DrainWarnings で出る。Issue #72）
            _generator.ReportWarnings(node.Rebuild(_world, chunk.Pos, _registry, _animatedBlockIds, _cutCells));
            chunk.MeshDirty = false;
            rebuilt++;
        }

        // 半径内が読み込み済みでメッシュも作り終えたら、起動の警告を 15 秒数え始める（#228）
        if (_warnings.Loading && _hud is not null && _manager.IsAreaReady(center))
            if (_warnings.FinishLoading() is { } ready) _hud.ShowMessage(ready.Text, ready.Seconds);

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
    /// <summary>断面の段より上（Y が段より大きい）のノードは隠す。断面が無ければ全部出す。</summary>
    private bool CutShows(int y) => _cut.Level is not int level || y <= level;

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
            node.Visible = CutShows(r.To.Y);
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
                // 静的メッシュがこの升を作り直すまで、ノードを出さない。作り直しは MaxRebuildPerFrame で遅れうるので、
                // 先に出すと古い静的な姿と二重に見える（#197）
                if (!_world.IsMeshSettledAt(pos)) continue;
                node = new AnimatedBlockNode();
                AddChild(node);
                var def = _registry.Get(_world.GetBlock(pos));
                var parts = def.Shape is { } shape ? ShapeResolver.StaticParts(shape) : Array.Empty<Box>();
                node.Setup(pos, def.Color, parts, _world.GetFacing(pos) ?? Facing.North);
                _animatedNodes[pos] = node;
            }
            node.Visible = CutShows(pos.Y);
            // アニメーションの無い状態では Play せず、ノードは最後の姿勢を保つ（未再生なら単位姿勢）
            if (_engine.CurrentPlayback(pos) is { } playback && _animations.TryGet(playback.AnimationId, out var anim))
                node.Play(anim, playback.StartSeconds);
        }

        // 集合から外れた位置のノードを片付ける。静的メッシュが追いつくまで残す（消したあとの穴を出さないため。#197）
        List<WorldPos>? stale = null;
        foreach (var pos in _animatedNodes.Keys)
            if (!_active.Contains(pos) && _world.IsMeshSettledAt(pos)) (stale ??= new()).Add(pos);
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
        if (what != NotificationWMCloseRequest) return;
        RequestClose();
    }

    /// <summary>閉じる要求（ウィンドウの ×・ポーズの「終了」）の処理。1 回目は全件保存して残し、2 回目で終了する。</summary>
    private void RequestClose()
    {
        // 起動を中止した場合は保存するものが無いので、そのまま終了する
        if (_startRefused) { GetTree().Quit(); return; }
        // 2回目の要求（保存に失敗して残した後）は、そのまま終了する
        if (_exitSaved) { GetTree().Quit(); return; }
        _artSession?.Close();
        // 保存していない絵は、閉じる前に一度だけ警告して残す。もう一度閉じると破棄して終了する（Issue #189）
        if (_artSession?.ConfirmDiscard(ArtDiscardAction.Close) == false)
        {
            if (_artUnsavedLabel is not null)
            {
                _artUnsavedLabel.Text = "保存していない絵があります。もう一度閉じると、保存せずに終了します";
                _artUnsavedLabel.Visible = true;
            }
            return;
        }
        _exitSaved = true;
        // 保存に失敗したら閉じない。画面に理由を出し、もう一度閉じると終了する
        if (SaveAll(int.MaxValue, retryGaveUp: true) is null) GetTree().Quit();
    }

    /// <summary>
    /// 解放前の保存に失敗したチャンクを警告する。チャンクは読み込まれたまま残り、毎フレーム再試行されるため、
    /// 新たに失敗したチャンクだけを警告し、成功または再読み込みで一覧から消えたものは忘れる。
    /// </summary>
    private void ReportUnloadSaveFailures(IReadOnlyList<ChunkPos> failed)
    {
        var current = new HashSet<ChunkPos>(failed);
        foreach (var pos in current)
            if (_unloadSaveFailed.Add(pos))
            {
                // 上限に達したかは ChunkManager の内部状態のため、ここからは判別できない。両方の場合を 1 文で伝える
                string message = $"チャンク {pos} を解放前に保存できなかった。解放前の保存は連続失敗が上限に達すると止まり、チャンクは読み込みのまま残る。定期保存と終了時の保存も、このチャンクを試すので、終了する前に保存を済ませること。";
                Warn(message);
                // ログだけでは気づけないため、画面にも同じ文を出す（SaveAll と同じ表示経路）
                _hud?.ShowMessage(message, 5.0);
            }
        _unloadSaveFailed.IntersectWith(current);
    }

    /// <summary>保存を止めている理由、または諦めた保存の件数を画面に出す。どちらも無ければ隠す。</summary>
    private void UpdateGaveUpLabel()
    {
        if (_gaveUpLabel is null) return;
        if (_save.SaveRefusedReason is { } reason)
        {
            // 復旧の案内は 3 行あり、パスも長い。上の行（ヒント・選択中のブロック・絵の警告）に重ねず、画面の幅で折り返す
            _gaveUpLabel.Position = new Vector2(8, 104);
            _gaveUpLabel.AutowrapMode = TextServer.AutowrapMode.Arbitrary;
            _gaveUpLabel.Size = new Vector2(GetViewport().GetVisibleRect().Size.X - 16, 0);
            _gaveUpLabel.Text = reason;
            _gaveUpLabel.Visible = true;
            return;
        }
        int n = _autosave.GaveUpCount;
        _gaveUpLabel.Visible = n > 0;
        if (n > 0) _gaveUpLabel.Text = AutosaveRunner.GaveUpStatusText(n);
    }

    /// <summary>
    /// ダーティなチャンクとワールド情報を保存する。保存の失敗はログに残し、画面にも出す（ログだけでは気づけないため）。
    /// 返り値は画面に出した失敗の文（失敗が無ければ null）。終了時（retryGaveUp）は world.json の失敗も文に含める。
    /// </summary>
    private string? SaveAll(int maxChunks, bool retryGaveUp = false)
    {
        // 一回の保存を一つのラウンドとし、前の保存で出た失敗が今回は出なかったら記憶を消す（#228）
        _warnings.BeginRound();
        var result = _autosave.Run(_world, _save, _registry, maxChunks, retryGaveUp);
        _savePending = result.Pending > 0;
        foreach (var w in result.Warnings) Warn(w);
        // 内部エラー（プログラムの不具合の可能性）は警告でなくエラーとして出す（#379）
        foreach (var error in result.InternalErrors) ReportInternalError(error);
        foreach (var pos in result.GaveUp) Warn($"チャンク {pos} の保存を諦めた（連続失敗の上限）。ディスクの空きを確認してほしい。");
        UpdateGaveUpLabel();
        string? message = result.Message;
        // 終了時は閉じ方の文を必ず出すため、前回までの「出した」記憶を消す（#228）
        if (retryGaveUp) { _saveNotice.ShouldShow(null); _finalNotice.ShouldShow(null); }
        // world.json の保存で例外が出ても画面に残るよう、先に画面に出す
        // 保存を止めている間は、同じ案内を一時表示で重ねず、常時表示の行を差し替える（終了時は閉じ方の文が付く）
        // 同じ失敗が 30 秒ごとに続くときは、画面の文を初回だけ出す（ログは毎回出る）（#228）
        bool showNow = _saveNotice.ShouldShow(message);
        if (message != null && _save.SaveRefusedReason != null && _gaveUpLabel != null) _gaveUpLabel.Text = message;
        else if (showNow) _hud?.ShowMessage(message!, 5.0);
        var worldInfo = SaveWorldInfo(result);
        var final = AutosaveRunner.ResultMessage(message, retryGaveUp, worldInfo == WorldInfoSaveOutcome.Failed, worldInfo == WorldInfoSaveOutcome.Skipped);
        // 結果の文も、変わったときだけ出す。同じ world.json の失敗が 30 秒ごとに続いても繰り返さない（#228）
        if (final != message && _finalNotice.ShouldShow(final)) _hud?.ShowMessage(final!, 5.0);
        _warnings.EndRound();
        return final;
    }

    /// <summary>
    /// 変更があった容器の中身を chests.json に書く。チャンクの保存が残っている・失敗しているときは、world.json と同じく書かない。
    /// 書けなかった（失敗）ときは true。書く必要が無い・書けない状態なら false。
    /// </summary>
    private bool SaveContainers(AutosaveResult result)
    {
        if (!_containersWritable || !_world.Containers.IsDirty) return false;
        if (result.Failed.Count > 0 || _autosave.GaveUpCount > 0 || result.Pending > 0) return false;
        try
        {
            ContainerFile.Save(_containersPath, _world.Containers);
            return false;
        }
        catch (System.IO.IOException e) { Warn(FailureText.Describe("容器の中身の保存に失敗した", e, _containersPath)); return true; }
        catch (System.UnauthorizedAccessException e) { Warn(FailureText.Describe("容器の中身の保存に失敗した", e, _containersPath)); return true; }
    }

    /// <summary>
    /// world.json を保存する。失敗は Failed（ログと終了時の文に残す）。チャンクの保存が残っていて書かなかったのは Skipped（失敗ではない。#365）。
    /// 読めなかった world.json などで書かない状態（SaveIfAllowed が null）は、失敗ではないので Written を返す。
    /// </summary>
    private WorldInfoSaveOutcome SaveWorldInfo(AutosaveResult result)
    {
        // 容器の中身は world.json より先に書く。書けなければ world.json も書かない（持ち物と中身の食い違いを残さないため）
        if (SaveContainers(result)) return WorldInfoSaveOutcome.Failed;
        try
        {
            var p = _player.GlobalPosition;
            // 有限でない座標は書かず、直前の有限な値を使う（#191）
            _lastFinitePlayer = new Vector3(
                (float)FiniteCoordinate.Keep(p.X, _lastFinitePlayer.X),
                (float)FiniteCoordinate.Keep(p.Y, _lastFinitePlayer.Y),
                (float)FiniteCoordinate.Keep(p.Z, _lastFinitePlayer.Z));
            p = _lastFinitePlayer;
            var info = new WorldInfo(_seed, p.X, p.Y, p.Z, _ticks.TickCount, _worldGenerator, Inventory: _playerState?.Inventory, GeneratorFingerprint: _worldGeneratorFingerprint, Health: _playerState?.HealthToSave, Hunger: _playerState?.HungerToSave, Stats: _playerState?.ExtraStatsToSave,
                SpawnX: _playerState?.RespawnPosition.X, SpawnY: _playerState?.RespawnPosition.Y, SpawnZ: _playerState?.RespawnPosition.Z,
                RespawnCountdown: _playerState?.IsDead == true ? _playerState.RespawnCountdown : null, WorldTime: _dayCycle.TimeOfDay, Flying: _player.Flying) { GeneratorRawJson = _worldGeneratorRaw };
            // チャンクの保存に失敗があれば world.json は書かず、前の状態を残す（#167）
            var saved = WorldInfoStore.SaveIfAllowed(_worldInfoPath, _worldInfoLoadStatus, info, result, _autosave.GaveUpCount);
            if (saved is null || saved.Ok) return WorldInfoSaveOutcome.Written;
            if (saved.SkippedForChunks)
            {
                // チャンクの保存が残っているための見送り。失敗ではないので画面には出さず、ログだけに残す（#365）。
                // 終了時の文（ResultMessage の Skipped）は変えない
                GD.Print(FailureText.Describe("ワールド情報は書かなかった（チャンクの保存が残っている）", saved.Error, _worldInfoPath));
                return WorldInfoSaveOutcome.Skipped;
            }
            Warn(FailureText.Describe("ワールド情報の保存に失敗した", saved.Error, _worldInfoPath));
            return WorldInfoSaveOutcome.Failed;
        }
        catch (System.IO.IOException e) { Warn(FailureText.Describe("ワールド情報の保存に失敗した", e, _worldInfoPath)); return WorldInfoSaveOutcome.Failed; }
        catch (System.UnauthorizedAccessException e) { Warn(FailureText.Describe("ワールド情報の保存に失敗した", e, _worldInfoPath)); return WorldInfoSaveOutcome.Failed; }
    }
}
