using Godot;
using SandBox.Core;
using SandBox.Core.Art;

namespace SandBox.GodotLayer;

/// <summary>
/// 名前の欄、保存・読み込みボタン、保存済みの一覧、1 行のメッセージ。
/// 名前の判定（ArtNames）と保存・読み込み（ArtFileStore）は Core が行い、ここは呼んで結果を表示するだけ。
/// </summary>
public partial class ArtSavePanel : VBoxContainer
{
    private ArtEditorSession? _session;
    private Action? _changed;
    // Fallback は res:// が書けないとき（エクスポート版）の退避先。ゲームの art: からは読まれない。
    private SaveRoots? _roots;
    private LineEdit? _name;
    private Button? _save;
    private Button? _load;
    private ItemList? _names;
    private Label? _message;

    /// <param name="changed">保存・読み込みの後に、画面を作り直すための通知。</param>
    /// <param name="roots">保存先と退避先（IsolatedSaveRoots.Resolve の結果）。</param>
    public void Setup(ArtEditorSession session, Action changed, SaveRoots roots)
    {
        _session = session;
        _changed = changed;
        _roots = roots;

        AddChild(new Label { Text = "Save / Load" });

        var nameField = new LineEdit { PlaceholderText = "name", FocusMode = Control.FocusModeEnum.Click };
        nameField.TextChanged += _ => ShowMessage(ApplyNameCheck() ?? "");
        // 名前欄にフォーカスがあっても Ctrl+S（macOS は Command+S）で保存できるようにする。
        // LineEdit が先に受けると文字として入る環境があり、_UnhandledKeyInput まで届かないため、ここで受ける。
        nameField.GuiInput += @event =>
        {
            if (@event is not InputEventKey { Pressed: true, Echo: false } saveKey) return;
            if (!ShortcutModifiers.IsPrimaryAlone(saveKey.CtrlPressed, saveKey.MetaPressed, saveKey.ShiftPressed, saveKey.AltPressed, OS.GetName() == "macOS")) return;
            // Ctrl+S は名前が不正でも保存を試す（不正なら理由が出る）。どちらでも文字は入れない（#498）。
            // 文字を入れると、Ctrl+B や Ctrl+S が名前欄に "b" や "s" として混ざる。
            if (saveKey.Keycode == Key.S) TrySave();
            if (!IsEditingShortcut(saveKey.Keycode)) nameField.AcceptEvent();
        };
        _name = nameField;
        AddChild(_name);

        var row = new HBoxContainer();
        _save = MakeButton("Save", () => TrySave());
        _load = MakeButton("Load", TryLoadNamed);
        row.AddChild(_save);
        row.AddChild(_load);
        AddChild(row);

        var names = new ItemList { CustomMinimumSize = new Vector2(0, 120), FocusMode = Control.FocusModeEnum.None };
        // 一覧を選ぶと、その名前を名前欄に入れる（読み込みの手間を減らすだけ）。
        // 代入では TextChanged が出ないため、判定を明示的に合わせる（#188: 選んだ名前で Save・Load が押せないのを防ぐ）。
        names.ItemSelected += index =>
        {
            nameField.Text = names.GetItemText((int)index);
            ShowMessage(ApplyNameCheck() ?? "");
        };
        _names = names;
        AddChild(_names);

        _message = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        AddChild(_message);

        ShowMessage(ApplyNameCheck() ?? "");
        ReloadNames();
    }

    /// <summary>保存済みの名前の一覧を読み直す。エディタを開くときと保存の後に呼ぶ。</summary>
    public void ReloadNames()
    {
        if (_names is null) return;
        _names.Clear();
        foreach (string name in new ArtFileStore(_roots!.Art).ListNames())
        {
            _names.AddItem(name);
        }
    }

    /// <summary>
    /// 保存する。名前が無効なら何もせず false を返す（Ctrl+S からも呼ぶ）。
    /// JSON → PNG の順に Core が書く。res:// に書けなければ退避先へ 1 回だけ退避する。
    /// </summary>
    public bool TrySave()
    {
        if (_session is null || _name is null || _roots is null) return false;
        string name = _name.Text;
        string? problem = ArtNames.DescribeProblem(name);
        if (problem is not null)
        {
            ShowMessage(problem);
            return false;
        }

        // 開いているストロークを先に閉じてから、キャンバスを読む（R-10）。
        _session.ReleasePointer();
        ArtCanvas canvas = _session.Canvas;

        ArtSaveResult result = new ArtFileStore(_roots!.Art).Save(name, canvas);
        bool fellBack = false;
        string? fallbackError = null;
        // どちらのファイルも新しくなっていないときだけ退避する。片方だけ新しい失敗は、隠さずに表示する。
        // 隔離モードでは退避先も同じ一時フォルダなので、書き直さない。
        if (!result.Ok && !result.JsonSaved && !result.PngSaved && _roots.Fallback != _roots.Art)
        {
            ArtSaveResult retry = new ArtFileStore(_roots.Fallback).Save(name, canvas);
            if (retry.Ok)
            {
                result = retry;
                fellBack = true;
            }
            else
            {
                fallbackError = retry.Error;
            }
        }

        if (!result.Ok)
        {
            ShowMessage(fallbackError is null
                ? result.Error
                : $"{result.Error}（user:// にも保存できない: {fallbackError}）");
            return false;
        }

        string kind = result.Overwrote ? "上書き" : "新規";
        string tail = fellBack
            ? "。user:// に保存した。ゲームの art: からは読み込まれない。"
            : "。反映は再起動後になる。";
        ShowMessage($"保存した（{kind}）: {name}{tail}");

        // 保存した内容を基準にする。以後の未保存の判定（閉じる前の警告）はこの時点からになる（Issue #189）
        _session.MarkSaved();
        ReloadNames();
        _changed?.Invoke();
        return true;
    }

    // 読み込みむ。失敗したら編集中の絵は置き換えず、理由を表示する。
    private void TryLoadNamed()
    {
        if (_session is null || _name is null) return;
        string name = _name.Text;
        string? problem = ArtNames.DescribeProblem(name);
        if (problem is not null)
        {
            ShowMessage(problem);
            return;
        }

        if (!new ArtFileStore(_roots!.Art).TryLoad(name, out ArtCanvas? canvas, out string error) || canvas is null)
        {
            ShowMessage(error);
            return;
        }

        // 読み込みめると分かってから、未保存の絵を捨ててよいか確かめる（Issue #189）
        if (!_session.ConfirmDiscard(ArtDiscardAction.Load))
        {
            ShowMessage("保存していない絵があります。もう一度 Load を押すと、破棄して読み込みます");
            return;
        }

        // ReplaceCanvas が開いているストロークを先に閉じる（R-10）。
        _session.ReplaceCanvas(canvas);
        // 読み込みんだ内容は保存済みの基準。未保存の警告は出さない（Issue #189）
        _session.MarkSaved();
        ShowMessage($"読み込みんだ: {name}");
        _changed?.Invoke();
    }

    // 名前の判定を表示用に返し、保存・読み込みボタンの有効・無効を合わせる。有効なら null。
    /// <summary>名前欄の標準の編集操作（全選択・コピー・貼り付け・切り取り・やり直し）。これだけは LineEdit に任せる。</summary>
    private static bool IsEditingShortcut(Key keycode) =>
        keycode is Key.A or Key.C or Key.V or Key.X or Key.Z or Key.Y;

    private string? ApplyNameCheck()
    {
        string? problem = ArtNames.DescribeProblem(_name?.Text);
        if (_save is not null) _save.Disabled = problem is not null;
        if (_load is not null) _load.Disabled = problem is not null;
        return problem;
    }

    private Button MakeButton(string text, Action action)
    {
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += action;
        return button;
    }

    private void ShowMessage(string text)
    {
        if (_message is not null) _message.Text = text;
    }
}
