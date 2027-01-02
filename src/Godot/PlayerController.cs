using System;
using System.Collections.Generic;
using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>WASD + マウスで動くプレイヤー（目の位置のカメラ）。移動の規則は Core の PlayerMotion（歩行と飛行、#283）。</summary>
public partial class PlayerController : Camera3D
{
    // 感度は 0 〜 LookLimits.MaxSensitivity に収める（大きすぎると視点が一瞬で飛ぶ・NaN が入る、#205）
    [Export]
    public float MouseSensitivity
    {
        get => _mouseSensitivity;
        set => _mouseSensitivity = LookLimits.ClampSensitivity(value);
    }
    private float _mouseSensitivity = 0.003f;

    /// <summary>ブロック操作の到達距離。</summary>
    [Export] public float ReachDistance { get; set; } = PlayerMotion.Reach;

    private float _yaw;
    private float _pitch;
    private World? _world;
    private readonly PlayerMotion _motion = new();
    private BlockCollision? _collision;
    private AnimationRegistry? _animations;
    /// <summary>マウスが出ている間の移動の入力（何も押していない。重力は働く）。</summary>
    private readonly MovementKeys _noKeys = new();
    private BlockRegistry? _registry;
    private ushort _selectedId;
    /// <summary>設置するブロックが決まっているか。false のとき（base:stone 未登録など）は置かない。空気（0）を置くことは無い。</summary>
    private bool _hasSelection;
    private BehaviorEngine? _engine;
    /// <summary>操作者（この PlayerController の持ち物）。Interact に渡し、has / take / give の対象にする。Setup で 1 つだけ受け取る。</summary>
    private PlayerState? _actor;
    /// <summary>持ち物のアイテム定義。選んでいる設置ブロックを置くアイテムの ID を引くのに使う（interact_items の照合）。</summary>
    private ItemRegistry? _items;
    private IReadOnlyList<ushort> _placeable = System.Array.Empty<ushort>();
    private readonly StructureSelection _selection = new();
    private StructureLibrary? _library;
    private StructureStore? _store;
    private Action<string> _showMessage = _ => { };
    /// <summary>画面に出さずに残す警告の出口（Main の Warn）。既定はログだけ。</summary>
    private Action<string> _warn = text => GD.PushWarning(text);
    private Action<string?> _showHint = _ => { };
    private Action<string?> _showSelection = _ => { };
    /// <summary>構造物モード中の 2 行目に出す材料数。範囲を確定した時点の値で、次の角 A かモード切替で消す。</summary>
    private string? _materialLine;
    /// <summary>範囲の角 A を置いた後の材料数の予告（狙いが変わったときだけ数え直す。#51 (c)）。</summary>
    private readonly MaterialPreview _materialPreview = new();
    /// <summary>高さ固定（水平層ロック）。固定中は置き先を固定した層の上に揃える（Core の LayerLock）。</summary>
    private readonly LayerLock _layerLock = new();
    /// <summary>断面ビュー（表示のみ）。状態は Main が持ち、ここでは切り替えと段の変更だけをする。</summary>
    private CutView? _cut;

    /// <summary>Main から World と Registry を受け取る。設置するブロックは initialBlockName（mod JSON 由来）を優先し、未指定・未登録なら placeable の先頭にする。</summary>
    public void Setup(World world, BlockRegistry registry, ItemRegistry items, BehaviorEngine engine, IReadOnlyList<ushort> placeable, PlayerState actor, string? initialBlockName = null)
    {
        _world = world;
        _registry = registry;
        _items = items;
        _engine = engine;
        _placeable = placeable;
        _actor = actor;
        _collision = new BlockCollision(world, AnimationPoseAt);
        // 初期値が未登録・空気のときの決め方と警告は Core（InitialBlockChoice）。空気は置かない（#180）
        ushort? initialId = !string.IsNullOrEmpty(initialBlockName) && registry.TryIdOf(initialBlockName, out var id) ? id : null;
        var choice = InitialBlockChoice.Choose(initialId, initialBlockName, placeable);
        if (choice.Id is { } chosen)
        {
            _selectedId = chosen;
            _hasSelection = true;
        }
        if (choice.Warning is { } warning) _warn(warning);
    }

    /// <summary>開いたドアなど、動いた形の当たり判定に使うアニメーションの定義を受け取る。</summary>
    public void SetAnimations(AnimationRegistry animations) => _animations = animations;

    private (AnimationDefinition, float)? AnimationPoseAt(WorldPos p) =>
        _engine?.CurrentPlayback(p) is { } playback && _animations is not null && _animations.TryGet(playback.AnimationId, out var def)
            ? (def!, playback.StartSeconds) : null;

    /// <summary>飛行中か。ゲームは歩行で始まる。</summary>
    public bool Flying
    {
        get => _motion.Flying;
        set => _motion.Flying = value;
    }

    /// <summary>警告を画面にも出す出口を受け取る（#83）。Setup より前に呼ぶ。</summary>
    public void SetWarningSink(Action<string> warn) => _warn = warn;

    /// <summary>構造物テンプレートの操作に必要なものを受け取る。store が null なら保存しない（確認用の起動）。</summary>
    public void SetupStructures(StructureLibrary library, StructureStore? store, BlockRegistry registry, Action<string> showMessage)
    {
        _library = library;
        _store = store;
        _registry ??= registry;
        _showMessage = showMessage;
    }

    /// <summary>断面ビューの状態を受け取る。メッシュの作り直しは Main が同じ状態を見て行う。</summary>
    public void SetCutView(CutView cut) => _cut = cut;

    /// <summary>通常モードで「置く向き」を常時表示する先を受け取る。null を渡すと隠す。</summary>
    public void SetPlacementHint(Action<string?> showHint) => _showHint = showHint;

    /// <summary>設置するブロックの表示名を受け取る先。null を渡すと隠す。</summary>
    public void SetSelectionHint(Action<string?> showSelection) => _showSelection = showSelection;

    public override void _Ready()
    {
        Input.MouseMode = Input.MouseModeEnum.Captured;
        CreatePreviewBox();
        _ghost = new StructureGhostNode();
        AddChild(_ghost);
    }

    /// <summary>マウス状態の決まり（Esc の切り替え、エディタの開閉）。Godot 非依存の Core 側。</summary>
    private readonly MouseCaptureState _mouse = new();

    /// <summary>ポーズのメニューが開いているか（Esc で開閉する。時間と移動を止める。#513）。</summary>
    public bool Paused => _mouse.Paused;

    /// <summary>時間（ティック・空腹・モブ・液体）を止めているか。ポーズ中またはアートエディタ中。Main が時間を進めるかの判定に使う。</summary>
    public bool TimeStopped => _mouse.TimeStopped;

    /// <summary>
    /// アートエディタが開いている間、入力と移動を止める。
    /// このクラスは _UnhandledInput と _Process だけを使うので、その 2 つを止める。
    /// 閉じるとマウスは必ず取り込み（Captured）に戻る（ポーズ中を除く）。
    /// </summary>
    public void SetEditing(bool editing)
    {
        if (editing == _mouse.Editing) return;
        _mouse.SetEditing(editing);
        ApplyFrozen();
    }

    /// <summary>ポーズのメニューの「再開」。取り込みに戻り、時間と移動が進む。</summary>
    public void Resume()
    {
        _mouse.Resume();
        ApplyFrozen();
    }

    /// <summary>
    /// 止める状態（ポーズ・エディタ）の見た目と入力を、マウス状態に合わせる。
    /// 止めている間は、移動・予告・ヒントを出さない。ポーズ中は Esc だけを受ける（Editing 中は入力を止める）。
    /// </summary>
    private void ApplyFrozen()
    {
        // 開閉のどちらでも、入力が止まっている間に離された移動キーは届かない。古い判定も残さない（#136）
        _keys.Clear();
        _ghostCheck.Forget();
        bool frozen = _mouse.TimeStopped;
        if (frozen)
        {
            _showHint(null);
            _materialLine = null;
            _materialPreview.Reset();
            if (_previewBox is not null) _previewBox.Visible = false;
            _ghost?.HideGhost();
            _ghostRefusal = null;
        }
        SetProcess(!frozen);
        SetProcessUnhandledInput(!_mouse.Editing);
        ApplyMouseMode();
    }

    /// <summary>
    /// フォーカスの変化。フォーカスを外すと移動キーの離しが届かないことがあるので、押下は全部離した扱いにする（#136）。
    /// 戻ったときは、内部のマウス状態を Godot に押し直す。視点とクリックは内部の状態を見るので、両者をそろえる（#166）。
    /// </summary>
    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut)
        {
            _keys.Clear();
        }
        else if (what == NotificationApplicationFocusIn)
        {
            _keys.Clear();
            ApplyMouseMode();
        }
    }

    /// <summary>移動キーの押下状態。入力イベントから更新する（Godot の Input.IsKeyPressed は、フォーカス喪失で残ることがある）。</summary>
    private readonly MovementKeys _keys = new();

    private void ApplyMouseMode()
    {
        Input.MouseMode = _mouse.Mode == MouseCaptureMode.Captured
            ? Input.MouseModeEnum.Captured
            : Input.MouseModeEnum.Visible;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // Esc はポーズの開閉（Minecraft と同じ。#513）。ポーズ中は Esc 以外を受けない
        if (@event is InputEventKey { Keycode: Key.Escape } esc && EscapeKeyFilter.ShouldHandle(esc.Pressed, esc.Echo))
        {
            _mouse.Escape();
            ApplyFrozen();
            return;
        }
        if (_mouse.Paused) return;
        // 視点・クリックは内部の _mouse を見る（Godot の Input.MouseMode は見ない。#166）
        if (@event is InputEventMouseMotion motion && _mouse.Mode == MouseCaptureMode.Captured)
        {
            _yaw = LookLimits.WrapYaw(_yaw - motion.Relative.X * MouseSensitivity, _yaw);
            _pitch = LookLimits.ClampPitch(_pitch - motion.Relative.Y * MouseSensitivity, _pitch);
            Rotation = new Vector3(_pitch, _yaw, 0);
        }
        else if (@event is InputEventMouseButton { Pressed: true } button && _mouse.Mode == MouseCaptureMode.Captured)
        {
            if (button.ButtonIndex == MouseButton.Left) EditBlock(place: false);
            else if (button.ButtonIndex == MouseButton.Right)
            {
                // 操作できるブロックの上では操作を優先する（#482）。しゃがみ中は操作せず置く（Minecraft と同じ）。それ以外の構造物モードは構造物を置く
                if (_selection.Active && RightClickRule.Decide(HasTarget(), InteractUnderCursor(), Sneaking) == RightClickAction.Place) PlaceStructure();
                else EditBlock(place: true);
            }
            else if (button.ButtonIndex == MouseButton.Middle) PickBlock();
            else if (button.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown) CycleBlock(button.ButtonIndex == MouseButton.WheelUp ? +1 : -1);
        }
        else if (@event is InputEventKey { Pressed: true, Echo: false } digit
            && DigitOfKey(digit.Keycode) is var (number, keypad)
            && HotbarKeys.SlotFor(number, keypad, _selection.Active, digit.CtrlPressed, digit.MetaPressed, digit.ShiftPressed, digit.AltPressed, running: _motion.Sprinting) is int slot)
        {
            SelectSlot(slot);
        }
        else if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Key2 } key2 && ShortcutModifiers.IsNoModifier(key2.CtrlPressed, key2.MetaPressed, key2.ShiftPressed, key2.AltPressed))
        {
            _selection.ToggleMode();
            _materialLine = null;
            _materialPreview.Reset();
            _showMessage(_selection.Active ? "構造物モード: オン" : "構造物モード: オフ");
        }
        else if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Tab } tab && ShortcutModifiers.IsNoModifier(tab.CtrlPressed, tab.MetaPressed, tab.ShiftPressed, tab.AltPressed) && _selection.Active)
        {
            _selection.Cycle(_library?.Entries.Count ?? 0);
            ShowSelection();
        }
        else if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.R } rKey)
        {
            // R は構造物モードでだけ回す。通常モードでは何も回らないので、向きの決まり方を一言出す（#55）
            switch (RotateKeyRule.Decide(_selection.Active, rKey.CtrlPressed, rKey.MetaPressed, rKey.ShiftPressed, rKey.AltPressed))
            {
                case RotateKeyAction.Rotate:
                    _selection.Rotate();
                    ShowSelection();
                    break;
                case RotateKeyAction.ExplainNormalMode:
                    _showMessage(RotateKeyRule.NormalModeNotice);
                    break;
            }
        }
        else if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Key3 } key3 && ShortcutModifiers.IsNoModifier(key3.CtrlPressed, key3.MetaPressed, key3.ShiftPressed, key3.AltPressed) && _selection.Active)
        {
            PushCorner();
        }
        else if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Q } qKey && ShortcutModifiers.IsNoModifier(qKey.CtrlPressed, qKey.MetaPressed, qKey.ShiftPressed, qKey.AltPressed))
        {
            bool on = _preview.Toggle();
            _showMessage($"置く位置の予告: {(on ? "オン" : "オフ")}");
        }
        else if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Z } undoKey && ShortcutModifiers.IsPrimaryAlone(undoKey.CtrlPressed, undoKey.MetaPressed, undoKey.ShiftPressed, undoKey.AltPressed, OS.GetName() == "macOS"))
        {
            UndoLast();
        }
        else if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Y } redoKey && ShortcutModifiers.IsPrimaryAlone(redoKey.CtrlPressed, redoKey.MetaPressed, redoKey.ShiftPressed, redoKey.AltPressed, OS.GetName() == "macOS"))
        {
            RedoLast();
        }
        else if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.G } gKey && ShortcutModifiers.IsNoModifier(gKey.CtrlPressed, gKey.MetaPressed, gKey.ShiftPressed, gKey.AltPressed))
        {
            ToggleLayerLock();
        }
        else if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.X } xKey && ShortcutModifiers.IsNoModifier(xKey.CtrlPressed, xKey.MetaPressed, xKey.ShiftPressed, xKey.AltPressed))
        {
            ToggleCut();
        }
        else if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Pageup or Key.Pagedown } pageKey
            && ShortcutModifiers.IsNoModifier(pageKey.CtrlPressed, pageKey.MetaPressed, pageKey.ShiftPressed, pageKey.AltPressed)
            && _cut is { Enabled: true } cut)
        {
            cut.Move(pageKey.Keycode == Key.Pageup ? +1 : -1);
            ShowCut();
        }
        else if (@event is InputEventKey { Echo: false } moveKey && MoveKeyOf(moveKey.Keycode) is { } mk)
        {
            _keys.Set(mk, moveKey.Pressed);
            // 押した瞬間は別に伝える（短い押下のジャンプと、2 回押しの飛行切り替え・走り）
            if (moveKey.Pressed && _mouse.Mode == MouseCaptureMode.Captured) _motion.Press(mk);
        }
    }

    /// <summary>移動に使うキー（WASD・Space・Shift・Ctrl）。それ以外は null。</summary>
    private static MoveKey? MoveKeyOf(Key key) => key switch
    {
        Key.W => MoveKey.Forward,
        Key.S => MoveKey.Back,
        Key.A => MoveKey.Left,
        Key.D => MoveKey.Right,
        Key.Space => MoveKey.Up,
        Key.Shift => MoveKey.Down,
        Key.Ctrl => MoveKey.Sprint,
        _ => null,
    };

    public override void _Process(double delta)
    {
        // マウスが出ている間（Esc で解放した後）はキーによる移動を止める（#484）。重力は働く
        if (_collision is not null)
        {
            // 移動の規則は Core（ブラウザと共用、#532）
            var p = GlobalPosition;
            var keys = _mouse.Mode == MouseCaptureMode.Captured ? _keys : _noKeys;
            bool canSprint = _actor is null || _actor.Hunger > PlayerMotion.SprintHungerThreshold;
            var next = _motion.Update(_collision, new Vec3(p.X, p.Y, p.Z), delta, _yaw, keys, canSprint);
            GlobalPosition = new Vector3(next.X, next.Y, next.Z);
            // 着地の落下ダメージ（#479。規則は Core の FallDamage）
            _actor?.ReduceHealth(_motion.TakeFallDamage());
        }

        UpdateStructureGhost(delta);
        UpdatePlacementHint();
        UpdatePlacementPreview();
    }

    /// <summary>置く位置の予告に使う半透明の箱。World の子にはせず、カメラの子で TopLevel にして絶対座標で置く。</summary>
    private MeshInstance3D? _previewBox;
    private StandardMaterial3D? _previewOkMaterial;
    private StandardMaterial3D? _previewNgMaterial;
    private readonly PlacementPreview _preview = new();

    private void CreatePreviewBox()
    {
        _previewOkMaterial = PreviewMaterial(new Color(1f, 1f, 1f, 0.3f));
        _previewNgMaterial = PreviewMaterial(new Color(1f, 0.2f, 0.2f, 0.4f));
        _previewBox = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = Vector3.One },
            TopLevel = true,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        AddChild(_previewBox);
    }

    private static StandardMaterial3D PreviewMaterial(Color color) => new()
    {
        AlbedoColor = color,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
    };

    /// <summary>
    /// 置く位置に半透明の箱を出す。通常モードで、予告がオンのときだけ。
    /// 単体ブロックの設置だけを対象にする（構造物モード中、右クリックが操作になる動く block の上は出さない）。
    /// 置けない（範囲外、または空気でない）マスは赤くする。
    /// </summary>
    private void UpdatePlacementPreview()
    {
        if (_previewBox is null) return;
        if (!_preview.Enabled || _selection.Active || PreviewTarget() is not { } target)
        {
            _previewBox.Visible = false;
            return;
        }
        _previewBox.Visible = true;
        _previewBox.GlobalPosition = new Vector3(target.X + 0.5f, target.Y + 0.5f, target.Z + 0.5f);
        _previewBox.MaterialOverride = CanPlaceAt(target) ? _previewOkMaterial : _previewNgMaterial;
    }

    /// <summary>予告の位置。EditBlock(place: true) が置く先と同じ規則で決める。置かれない場合は null。</summary>
    private WorldPos? PreviewTarget()
    {
        if (_world is null || _registry is null) return null;
        // 高さ固定中は、視線が何にも当たらなくても（空中でも）固定した層の上に置ける。操作できるブロックの上だけは予告を出さない
        if (_layerLock.Enabled) return InteractUnderCursor() && !Sneaking ? null : LockedPlaceTarget();
        if (RaycastLook() is not { } h || h.Adjacent == h.Block) return null;
        // interact を宣言したブロックへの右クリックは設置ではなく操作になるので、予告を出さない（しゃがみ中は設置）
        if (!Sneaking && _engine is not null && _engine.AcceptsInteract(_world.GetBlock(h.Block), HeldItemId())) return null;
        return h.Adjacent;
    }

    /// <summary>置けるか。予告の色と設置の判定は、どちらも Core の SinglePlacement.CanPlace を使う。</summary>
    private bool CanPlaceAt(WorldPos target) => _world is not null && PlacementRefusal(target) is null;

    /// <summary>今の向きで選択中のブロックを target に置けない理由。自分の体と重なる置き方も断る（#283）。</summary>
    private string? PlacementRefusal(WorldPos target)
    {
        if (_world is null) return null;
        var d = -GlobalTransform.Basis.Z;
        var body = PlayerMotion.Body(new Vec3(GlobalPosition.X, GlobalPosition.Y, GlobalPosition.Z));
        return SinglePlacement.Refusal(_world, target, body, _hasSelection ? _selectedId : (ushort)0, FacingMath.FromLook(d.X, d.Z));
    }

    /// <summary>構造物を置く前の半透明の表示。TopLevel で絶対座標に置く。</summary>
    private StructureGhostNode? _ghost;
    private StructureTemplate? _ghostTemplate;
    private int _ghostTurns;
    /// <summary>判定の結果と、作り直す時期の決まり（Core）。アートエディタの開閉で捨てる（#136）。</summary>
    private readonly StructureGhostCheck _ghostCheck = new();
    private string? _ghostRefusal;
    private string? _ghostLoggedError;

    /// <summary>
    /// 構造物モードで、置く位置にテンプレートの半透明の表示を出す。通常モードでは隠す。Q（予告）がオフのときも隠す。
    /// 判定（Check）は、位置・選択・回転が変わったときと 0.2 秒ごとだけ行う（毎フレームの走査を避ける）。
    /// 置けないときは理由（PlaceResult の Describe）を _ghostRefusal に入れ、ヒント行に出す。
    /// </summary>
    private void UpdateStructureGhost(double delta)
    {
        if (_ghost is null) return;
        _ghostCheck.Advance(delta);

        var entry = _selection.Active && _preview.Enabled && _world is not null && _library is not null
            ? _selection.Selected(_library.Entries)
            : null;
        // 右クリックが操作になる対象（interact を宣言したブロック）の上では予告を出さない（#482、RightClickRule と同じ判定）
        if (entry is null || PlaceTarget() is not { } target
            || !RightClickRule.ShowsStructurePreview(HasTarget(), InteractUnderCursor(), Sneaking))
        {
            _ghost.HideGhost();
            _ghostRefusal = null;
            _ghostCheck.Forget();
            return;
        }

        var turns = _selection.QuarterTurns;
        var shapeChanged = !ReferenceEquals(entry.Template, _ghostTemplate) || turns != _ghostTurns;
        // Build・SetShape・Check を守る。_Process から毎フレーム呼ばれるため、例外を外へ出すと Godot が落ちる。失敗時は予告を隠し、理由だけ出す
        var shapeSet = false;
        try
        {
            if (shapeChanged)
            {
                _ghost.SetShape(StructureGhost.Build(entry.Template, turns, _registry!));
                shapeSet = true;
            }

            if (_ghostCheck.NeedsCheck(target, shapeChanged))
            {
                _ghostCheck.Store(target, StructurePlacer.Check(_world!, entry.Template, turns, target));
                _ghostLoggedError = null;
            }
        }
        catch (Exception e)
        {
            // 失敗が続く間は毎回ここへ来るため、理由が変わったときだけ記録する
            if (e.Message != _ghostLoggedError)
            {
                _ghostLoggedError = e.Message;
                GD.PushError($"構造物の予告を作れなかった: {e.Message}");
            }
            _ghostCheck.Store(target, null);
        }

        if (shapeSet)
        {
            // 作れた後で覚える。失敗したら次のフレームで作り直し、古い形を出さない
            _ghostTemplate = entry.Template;
            _ghostTurns = turns;
        }

        if (_ghostCheck.Result is not { } shown)
        {
            _ghost.HideGhost();
            _ghostRefusal = "構造物の予告を作れません";
            return;
        }

        var result = shown;
        _ghostRefusal = result.IsOk ? null : result.Describe();
        _ghost.Show(target, result.IsOk, result.FirstPos);
    }

    /// <summary>通常モードのとき、選択中のブロックが向きを持つなら、今の視線で置く向きを表示する。構造物モード中は置く向きの代わりに、置けない理由と確定した範囲の材料数を表示する（R が構造物の回転なので置く向きは出さない）。</summary>
    private void UpdatePlacementHint()
    {
        if (_registry is null) { _showHint(null); return; }
        if (_selection.Active)
        {
            // 角 A を置いた後は、狙いの先までの材料数を予告する（角が変わったときだけ数える）。確定した後の数は、確定時の行を残す
            if (_selection.CornerA is { } cornerA && _world is not null)
                _materialLine = _materialPreview.Update(_world, cornerA, RaycastLook() is { } aim ? aim.Block : null);
            // 置けない理由は今すぐ直す情報なので上、材料数は範囲を確定した時点の情報なので下に並べる
            _showHint(WithLockLine(_ghostRefusal is not null && _materialLine is not null ? $"{_ghostRefusal}\n{_materialLine}" : _ghostRefusal ?? _materialLine));
            return;
        }
        // 容器を見ているときは、その中身を 1 行で出す（右クリックは操作になり、置く予告は出さないため、この行を使う）
        if (_world is not null && RaycastLook() is { } containerLook && _world.ContainerCapacityAt(containerLook.Block) is { } cap)
        {
            _showHint(ContainerOperation.Describe(_world.Containers, containerLook.Block, cap));
            return;
        }
        var d = -GlobalTransform.Basis.Z;
        bool hasFacing = _registry.Get(_selectedId).Shape?.HasFacing == true;
        // 右クリックで実際に置かれるときだけ向きを出す（#179）。置き先・操作対象・置けるかは予告と同じ判定を使う
        var target = _world is null ? null : PreviewTarget();
        bool interact = _world is not null && _engine is not null && RaycastLook() is { } look
            && _engine.AcceptsInteract(_world.GetBlock(look.Block), HeldItemId());
        bool canPlace = target is { } t && CanPlaceAt(t);
        bool show = PlacementHintRule.ShowsFacing(hasFacing, target is not null, interact, canPlace);
        _showHint(WithLockLine(show ? FacingMath.PlacementText(hasFacing, d.X, d.Z) : null));
    }

    /// <summary>ヒント行の先頭に「高さ固定」の一行を足す。固定していなければ text をそのまま返す。</summary>
    private string? WithLockLine(string? text) => (_layerLock.Describe(), text) switch
    {
        (null, var t) => t,
        (var line, null) => line,
        (var line, var t) => $"{line}\n{t}",
    };

    /// <summary>キーの数字（1〜9）とテンキーかどうか。数字以外のキーは null。枠を選ぶかは HotbarKeys（Core）が決める。</summary>
    private static (int Number, bool Keypad)? DigitOfKey(Key key) => key switch
    {
        Key.Key1 => (1, false),
        Key.Key2 => (2, false),
        Key.Key3 => (3, false),
        Key.Key4 => (4, false),
        Key.Key5 => (5, false),
        Key.Key6 => (6, false),
        Key.Key7 => (7, false),
        Key.Key8 => (8, false),
        Key.Key9 => (9, false),
        Key.Kp1 => (1, true),
        Key.Kp2 => (2, true),
        Key.Kp3 => (3, true),
        Key.Kp4 => (4, true),
        Key.Kp5 => (5, true),
        Key.Kp6 => (6, true),
        Key.Kp7 => (7, true),
        Key.Kp8 => (8, true),
        Key.Kp9 => (9, true),
        _ => null,
    };

    /// <summary>枠 index（数字キーの 0〜8）の設置ブロックを選ぶ。空の枠は選ばず、選択を変えずに一言出す（#119）。</summary>
    private void SelectSlot(int slot)
    {
        if (_registry is null) return;
        if (PlaceableSlots.AtSlot(_placeable, slot) is not { } id)
        {
            _showMessage(PlaceableSlots.EmptySlotNotice(slot));
            return;
        }
        SelectBlock(id);
    }

    /// <summary>設置するブロックを id で選ぶ。バーの枠か、ホイール・中クリックで選ばれた一覧の中の候補。</summary>
    private void SelectBlock(ushort id)
    {
        if (_registry is null) return;
        _selectedId = id;
        _hasSelection = true;
        var def = _registry.Get(_selectedId);
        var shown = BlockDisplayName.Choose(def.DisplayName, def.Name);
        _showSelection($"選択: {shown}");
        GD.Print($"設置ブロック: {shown}");
    }

    /// <summary>ホイール: 設置候補の一覧（数字キーの枠の外も含む）を前後に 1 つ送って選ぶ（#202）。</summary>
    private void CycleBlock(int delta)
    {
        if (_registry is null || _placeable.Count == 0) return;
        if (PlaceableCycle.Step(_placeable, _hasSelection ? (ushort?)_selectedId : null, delta) is not { } id) return;
        SelectBlock(id);
    }

    /// <summary>中クリック（Pick Block）: 視線の先のブロックが設置の候補にあれば、それを選ぶ。無ければ何もしない。</summary>
    private void PickBlock()
    {
        if (_world is null || _registry is null) return;
        if (RaycastLook() is not { } h) return;
        var id = _world.GetBlock(h.Block);
        if (PlaceableSlots.IndexOf(_placeable, id) is null) return;
        SelectBlock(id);
    }

    /// <summary>設置するブロックの名前（"base:stone" など）。</summary>
    public string SelectedBlockName => _registry is null || !_hasSelection ? "" : _registry.Get(_selectedId).Name;

    /// <summary>選んでいる設置ブロックの枠 index（0〜8）。未選択、またはバーに無いブロックなら null。アイテムバーの強調に使う。</summary>
    public int? SelectedSlotIndex => ItemBarSlots.SelectedIndex(_placeable, _hasSelection ? (ushort?)_selectedId : null);

    /// <summary>視線の先のブロックの名前。何にも当たらなければ null。</summary>
    public string? LookBlockName()
    {
        if (RaycastLook() is not { } hit || _world is null || _registry is null) return null;
        return _registry.Get(_world.GetBlock(hit.Block)).Name;
    }

    /// <summary>視点を設定する。yawDegrees は 0 が北（-Z）で、正で左回り。</summary>
    public void SetLook(double yawDegrees, double pitchDegrees)
    {
        // 上下は ±90° を超えない（超えると画面が逆さまになる）。有限でない値は無視する
        (_yaw, _pitch) = LookLimits.FromDegrees(yawDegrees, pitchDegrees, _yaw, _pitch);
        Rotation = new Vector3(_pitch, _yaw, 0);
    }

    /// <summary>視線の先のブロックを探す。</summary>
    private RayHit? RaycastLook() => RaycastLook(ReachDistance);

    /// <summary>視線の先のブロックを、距離 reach まで探す。</summary>
    private RayHit? RaycastLook(double reach)
    {
        if (_world is null || _registry is null) return null;
        var o = GlobalPosition;
        var d = -GlobalTransform.Basis.Z;
        var registry = _registry;
        // 断面で隠したブロックは視線に当たらない（#76）。表示しているものだけを狙える。
        // 未登録の ID は代替の立方体で描くので、視線にも固体として当てる（例外にしない。#380）
        return VoxelRaycast.Cast(_world, new Vec3(o.X, o.Y, o.Z), new Vec3(d.X, d.Y, d.Z), (float)reach,
            id => !registry.TryGet(id, out var def) || def.IsOpaque || def.Shape is not null, _cut);
    }

    private void ShowSelection()
    {
        if (_library is null) return;
        _showMessage(_selection.Describe(_library.Entries));
    }

    /// <summary>視線の先に何かブロックが当たっているか。</summary>
    private bool HasTarget() => RaycastLook() is not null;

    /// <summary>しゃがんでいるか（歩行中の Shift。飛行中は下降なので数えない）。しゃがみ中の右クリックは設置になる（#482）。</summary>
    private bool Sneaking => _mouse.Mode == MouseCaptureMode.Captured && !_motion.Flying && _keys.IsHeld(MoveKey.Down);

    /// <summary>視線の先のブロックが操作できる（interact を宣言し、持ち物がその対象）か。</summary>
    private bool InteractUnderCursor()
    {
        if (_world is null || _engine is null || RaycastLook() is not { } h) return false;
        return _engine.AcceptsInteract(_world.GetBlock(h.Block), HeldItemId());
    }

    /// <summary>
    /// いま持っている（選んでいる）アイテムの ID。選んでいる設置ブロックを置くアイテムを探す。無ければ null。
    /// 持ち物は設置ブロックで表すので、places_block がそのブロックのアイテムを返す。
    /// </summary>
    private ushort? HeldItemId()
    {
        if (_items is null || !_hasSelection) return null;
        for (var i = 0; i < _items.Count; i++)
            if (_items.Get((ushort)i).PlacesBlock == _selectedId) return (ushort)i;
        return null;
    }

    /// <summary>設置先のマス。視線が何にも当たらない、または視点がブロック内（Adjacent == Block）なら null。</summary>
    private WorldPos? PlaceTarget()
    {
        if (_layerLock.Enabled) return LockedPlaceTarget();
        if (RaycastLook() is not { } h) return null;
        if (h.Adjacent == h.Block) return null;
        // 断面の上（隠れた段）には置かない。置いても見えない
        if (Hidden(h.Adjacent)) return null;
        return h.Adjacent;
    }

    /// <summary>
    /// 高さ固定中の置き先: 視線が固定した層の中心の高さを切るマス。視点から交点まで他のブロックが無いことが条件。
    /// 視線が何にも当たらなくてもよい（空中に並べるための機能）。届かない、交点が後ろ、手前に物があるときは null。
    /// </summary>
    private WorldPos? LockedPlaceTarget()
    {
        if (_world is null || _layerLock.Layer is not int layer) return null;
        var o = GlobalPosition;
        var d = -GlobalTransform.Basis.Z;
        if (LayerLock.Crossing(new Vec3(o.X, o.Y, o.Z), new Vec3(d.X, d.Y, d.Z), layer, ReachDistance) is not { } crossing)
            return null;
        if (Hidden(crossing.Cell)) return null;
        // 交点より手前（少し手前まで）に別のブロックがあれば、その向こうには置かない。交点のマス自体は判定の対象（置けるかは CanPlace が決める）
        if (RaycastLook(crossing.Distance - LayerSightMargin) is not null) return null;
        return crossing.Cell;
    }

    /// <summary>マス p が断面で隠れているか（表示されていないマス）。</summary>
    private bool Hidden(WorldPos p) => _cut is { Enabled: true } cut && cut.Hides(p);

    /// <summary>高さ固定の視線判定で、交点の手前を何ブロック分まで見るか。交点のマスにある物を手前の物と数えないための余白。</summary>
    private const double LayerSightMargin = 0.01;

    /// <summary>選択中のテンプレートを視線の先に置く。置く規則と回転は Core が持つ。</summary>
    private void PlaceStructure()
    {
        if (_world is null || _library is null) return;
        var entries = _library.Entries;
        if (_selection.Selected(entries) is not { } entry)
        {
            _showMessage("構造物が選ばれていません（Tab で選択）");
            return;
        }
        if (PlaceTarget() is not { } target) return;
        try
        {
            var result = RecordUnit("構造物を置く", () => StructurePlacer.Place(_world, entry.Template, _selection.QuarterTurns, target), out var recorded);
            if (recorded == UndoEndResult.Rejected)
            {
                var refused = $"置けません: 一度に変えられる数（{UndoJournal.MaxCells} 個）を超えています";
                _showMessage(refused);
                GD.PushWarning(refused);
                return;
            }
            var text = result.Describe();
            _showMessage(text);
            if (result.IsOk) GD.Print(text);
            else GD.PushWarning(text);
        }
        catch (Exception e)
        {
            GD.PushError($"構造物を置けなかった: {e.Message}");
            _showMessage($"置けません: {e.Message}");
        }
    }

    /// <summary>視線の先のブロックを範囲の角にする。2 回目で範囲を保存する。</summary>
    private void PushCorner()
    {
        if (_world is null || _library is null) return;
        if (RaycastLook() is not { } h) return;
        if (_selection.PushCorner(h.Block) is not { } box)
        {
            _materialLine = null;
            _materialPreview.Reset();
            _showMessage($"角 A: ({h.Block.X}, {h.Block.Y}, {h.Block.Z})");
            return;
        }
        // 保存の有無より前に数える。確認用の起動（保存なし）や、上限超えで保存に失敗した範囲でも数は出る。
        // 予告は消して、確定した範囲の数を残す（#51 (c)）
        _materialPreview.Reset();
        _materialLine = MaterialCountText.Format(MaterialCount.Count(_world, box.A, box.B));
        if (_store is null)
        {
            _showMessage("保存できません（確認用の起動）");
            return;
        }
        try
        {
            var capture = StructureCapture.Capture(_world, box.A, box.B, null);
            if (capture.Template is null)
            {
                _showMessage(capture.Message);
                GD.PushWarning(capture.Message);
                return;
            }
            var name = StructureNames.AutoName(DateTime.Now);
            _store.Save(name, capture.Template);
            var report = new LoadReport();
            _library.RefreshPlayer(_store, _registry!, report);
            // 範囲のコピーは、保存した範囲をそのまま選ぶ（右クリックですぐ置ける。#41）
            var copyId = StructureNames.UserId(name);
            _selection.KeepSelectionById(copyId, _library.Entries);
            foreach (var w in report.Warnings) _warn(w);
            var text = $"コピーした: {copyId}（右クリックで置けます）";
            _showMessage(text);
            GD.Print(text);
        }
        catch (Exception e)
        {
            GD.PushError($"構造物の保存に失敗した: {e.Message}");
            _showMessage($"保存に失敗した: {e.Message}");
        }
    }

    /// <summary>G: 今の置き先の層を固定する。固定中に押すと解除する。</summary>
    private void ToggleLayerLock()
    {
        if (_layerLock.Enabled)
        {
            _layerLock.Unlock();
            ShowLockToggle();
            return;
        }
        // 固定する層は、いま視線が指している置き先の高さ（固定前の判定で決める）
        if (PlaceTarget() is not { } target)
        {
            _showMessage("高さ固定: 置く位置が視線の先にありません");
            return;
        }
        _layerLock.Lock(target.Y);
        ShowLockToggle();
    }

    /// <summary>G の切り替えの一言を出す。固定したときは出さない（ヒント行の「高さ固定: 層 Y=…」が出すため、二重表示になる。#75）。</summary>
    private void ShowLockToggle()
    {
        if (LayerLock.ToggleMessage(_layerLock.Enabled) is { } message) _showMessage(message);
    }

    /// <summary>X: 断面を切り替える。入れるときは今の目の高さの段から（PageUp / PageDown で動かす）。</summary>
    private void ToggleCut()
    {
        if (_cut is null) return;
        if (_cut.Toggle((int)Math.Floor(GlobalPosition.Y))) ShowCut();
        else _showMessage("断面: オフ");
    }

    /// <summary>断面の段を HUD に出す。</summary>
    private void ShowCut()
    {
        if (_cut?.Level is int level) _showMessage($"断面: 段 Y={level} より上を隠す（表示だけ。PageUp / PageDown で動かす）");
    }

    /// <summary>
    /// 高さ固定中の設置（右クリック）。視線が何にも当たらなくても、固定した層の上に置く。
    /// 操作できるブロックの上では、従来どおり操作になる。置けない理由は一言出す。
    /// </summary>
    private void PlaceOnLockedLayer()
    {
        if (_world is null) return;
        if (!Sneaking && InteractUnderCursor())
        {
            var hit = RaycastLook();
            if (hit is { } h) RunGuarded("操作", () => _engine?.Interact(h.Block, _actor));
            return;
        }
        if (LockedPlaceTarget() is not { } target)
        {
            _showMessage("高さ固定: この層は視線の先にありません（届かないか、手前に物があります）");
            return;
        }
        if (!_hasSelection)
        {
            _showMessage(InitialBlockChoice.NoSelectionNotice);
            return;
        }
        if (PlacementRefusal(target) is { } refusal)
        {
            _showMessage($"置けません: {refusal}");
            return;
        }
        var d = -GlobalTransform.Basis.Z;
        RecordUnit("ブロックを置く", () => _world.SetBlock(target, _selectedId, FacingMath.FromLook(d.X, d.Z)));
    }

    /// <summary>視線の先のブロックを破壊（Air化）または設置する。編集は World.SetBlock のみで行う。</summary>
    private void EditBlock(bool place)
    {
        if (_world is null || _registry is null) return;
        // 高さ固定中の設置は、視線が何にも当たらなくてもよい（空中に置く）ので、通常の経路とは分けて扱う
        if (place && _layerLock.Enabled)
        {
            PlaceOnLockedLayer();
            return;
        }
        var d = -GlobalTransform.Basis.Z;
        var hit = RaycastLook();
        if (hit is not { } h) return;

        // 行動定義が interact を宣言したブロックへの右クリックは設置ではなく操作（Interact）にする
        if (place && !Sneaking && _engine is not null && _engine.AcceptsInteract(_world.GetBlock(h.Block), HeldItemId()))
        {
            // 容器（チェストなど）は右クリックで中身を 1 個出し入れする（#69）。それ以外は行動の操作
            if (_world.ContainerCapacityAt(h.Block) is { } capacity) { OperateContainer(h.Block, capacity); return; }
            // 動作の対象外（有効集合に無い）のブロックは Interact が何もしないので、理由を出す（#108）
            if (!_engine.IsActiveAt(h.Block))
            {
                _showMessage("この動きブロックは今は操作できません（動作の対象外）");
                return;
            }
            RunGuarded("操作", () => _engine.Interact(h.Block, _actor));
            return;
        }

        // 視点がブロック内（Adjacent == Block）の場合は設置しない（PlaceTarget と同じ規則）。理由を一言出す（#101）
        if (place && PlaceTarget() is null)
        {
            _showMessage("ここには置けません（視点がブロックの中にあります）");
            return;
        }
        var target = place ? h.Adjacent : h.Block;

        if (place)
        {
            // 設置ブロック未決定（初期値の登録なし）のときは置かない（空気を置かないため）
            if (!_hasSelection)
            {
                _showMessage(InitialBlockChoice.NoSelectionNotice);
                return;
            }
            // 予告と同じ規則（空気のマスだけ、範囲内、読み込み済み）。空気でないマスには置かない。理由を一言出す（#101）
            if (PlacementRefusal(target) is { } refusal)
            {
                _showMessage($"置けません: {refusal}");
                return;
            }
            RecordUnit("ブロックを置く", () => _world.SetBlock(target, _selectedId, FacingMath.FromLook(d.X, d.Z)));
            return;
        }
        // 未読み込みチャンクや高さ範囲外への SetBlock は例外になるため、事前に確認する
        if (target.Y < 0 || target.Y >= Chunk.Height || _world.GetChunk(target.Chunk) is null) return;
        // 世界の底は壊せない。記録に残さず、理由だけを出す（保存の案内は Main が出す）
        if (_world.IsFloorLocked(target)) { _showMessage("世界の底は壊せません"); return; }
        // 壊せないブロック（unbreakable）は記録に残さず、理由だけを出す
        if (_world.IsUnbreakable(target)) { _showMessage("このブロックは壊せません"); return; }
        RecordUnit("ブロックを壊す", () => _world.SetBlock(target, 0));
    }

    /// <summary>容器の右クリック。持ち物の選択（HeldItemId）を使い、結果の一言を出す。中身は ContainerStore に入る。</summary>
    private void OperateContainer(WorldPos pos, int capacity)
    {
        if (_world is null || _actor is null) return;
        var held = HeldItemId() is ushort id && _items is not null ? _items.Get(id).Name : null;
        _showMessage(ContainerOperation.Interact(_world.Containers, pos, capacity, _actor, held).Message);
    }

    /// <summary>1 回の配置操作を Undo の単位で囲む。単位は必ず閉じる（RunUnit の finally）。Journal が無ければそのまま実行する。</summary>
    private T RecordUnit<T>(string description, Func<T> body, out UndoEndResult result)
    {
        // 世界を書き換えた後は、予告の判定（0.2 秒の再判定を待たず）を作り直す（#484）
        if (_world?.Journal is { } journal)
        {
            var value = journal.RunUnit(_world, description, body, out result);
            _ghostCheck.Forget();
            return value;
        }
        result = UndoEndResult.Kept;
        var kept = body();
        _ghostCheck.Forget();
        return kept;
    }

    private void RecordUnit(string description, Action body) =>
        RecordUnit(description, () => { body(); return 0; }, out _);

    /// <summary>直前の配置操作を元に戻す（Ctrl+Z）。戻せない理由はメッセージで示し、単位は残す。</summary>
    private void UndoLast()
    {
        if (_world?.Journal is not { } journal) return;
        RunGuarded("取り消し", () => _showMessage(journal.Undo(_world).Describe(redo: false)));
        _ghostCheck.Forget();
    }

    /// <summary>Core の例外を Godot の入力の処理（_Input 等）の外へ出さない（#378）。失敗は記録して一言出し、操作は続ける。
    /// 同じ例外が続いても、メッセージは 1 回ずつ出る（GD.PushError は毎回出るため、理由が変わったときだけ記録する）。</summary>
    private string? _guardLoggedError;
    private void RunGuarded(string what, Action body)
    {
        try
        {
            body();
        }
        catch (Exception e)
        {
            if (e.Message != _guardLoggedError)
            {
                _guardLoggedError = e.Message;
                GD.PushError($"{what}に失敗: {e.Message}");
            }
            _showMessage($"{what}に失敗した");
        }
    }

    /// <summary>直前に取り消した操作をやり直す（Ctrl+Y）。</summary>
    private void RedoLast()
    {
        if (_world?.Journal is not { } journal) return;
        RunGuarded("やり直し", () => _showMessage(journal.Redo(_world).Describe(redo: true)));
        _ghostCheck.Forget();
    }
}
