using Godot;
using SandBox.Core.Art;

namespace SandBox.GodotLayer;

/// <summary>
/// 正方形キャンバス（辺 16・32・64）の描画とマウス入力の翻訳だけを行う。編集規則は ArtEditorSession（Core）にある。
/// </summary>
public partial class ArtCanvasView : Control
{
    // 格子線を描くセルの最小の大きさ（画素）。これより細いと線が地の色を潰す。
    private const float MinGridCellPixels = 4f;

    private ArtEditorSession? _session;
    private Action? _changed;
    private int _hoverX = -1;
    private int _hoverY = -1;

    // 描く辺。キャンバスは差し替わるので保持せず、呼ぶたびに今のキャンバスから読む。Setup 前は既定の辺。
    private int GridSize => _session?.Canvas.Size ?? ArtCanvas.DefaultSize;

    public ArtCanvasView()
    {
        MouseFilter = MouseFilterEnum.Stop;
        // 表示の最小の大きさは辺によらず固定（辺 16 でも 64 でも同じ広さに収まる）。
        CustomMinimumSize = new Vector2(256, 256);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
    }

    /// <summary>セッションと、状態が変わったときに呼ぶ通知先を渡す。</summary>
    public void Setup(ArtEditorSession session, Action changed)
    {
        _session = session;
        _changed = changed;
    }

    // セルの大きさ（整数）と原点（中央寄せ）。ウィンドウの拡縮のたびに Size から求め直す。
    private float CellSize => Math.Max(1f, (float)Math.Floor(Math.Min(Size.X, Size.Y) / GridSize));

    private Vector2 Origin
    {
        get
        {
            float side = CellSize * GridSize;
            return new Vector2(
                (float)Math.Floor((Size.X - side) / 2f),
                (float)Math.Floor((Size.Y - side) / 2f));
        }
    }

    public override void _Draw()
    {
        float cell = CellSize;
        Vector2 origin = Origin;
        float side = cell * GridSize;

        // 市松模様の下地（透明が分かるように）
        Color light = new(0.80f, 0.80f, 0.80f);
        Color dark = new(0.62f, 0.62f, 0.62f);
        for (int y = 0; y < GridSize; y++)
        {
            for (int x = 0; x < GridSize; x++)
            {
                DrawRect(new Rect2(origin + new Vector2(x * cell, y * cell), new Vector2(cell, cell)),
                    ((x + y) & 1) == 0 ? light : dark);
            }
        }

        // 合成結果（Image / ImageTexture は使わず、セルごとに矩形で塗る）
        if (_session is not null)
        {
            byte[] rgba = _session.Canvas.CompositeRgba();
            for (int y = 0; y < GridSize; y++)
            {
                for (int x = 0; x < GridSize; x++)
                {
                    int i = (y * GridSize + x) * 4;
                    if (rgba[i + 3] == 0) continue;
                    DrawRect(new Rect2(origin + new Vector2(x * cell, y * cell), new Vector2(cell, cell)),
                        Color.Color8(rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]));
                }
            }
        }

        // 格子線（1 セルが細すぎるときは描かない）
        if (cell >= MinGridCellPixels)
        {
            Color grid = new(0f, 0f, 0f, 0.25f);
            for (int i = 0; i <= GridSize; i++)
            {
                float d = i * cell;
                DrawLine(origin + new Vector2(d, 0), origin + new Vector2(d, side), grid);
                DrawLine(origin + new Vector2(0, d), origin + new Vector2(side, d), grid);
            }
        }

        // ホバーセルの枠（キャンバスを差し替えた後の残りは辺の外なので描かない）
        if (_hoverX >= 0 && _hoverX < GridSize && _hoverY >= 0 && _hoverY < GridSize)
        {
            DrawRect(new Rect2(origin + new Vector2(_hoverX * cell, _hoverY * cell), new Vector2(cell, cell)),
                new Color(1f, 0.9f, 0.2f), filled: false, width: 2f);
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_session is null) return;

        switch (@event)
        {
            case InputEventMouseButton button:
                if (button.ButtonIndex != MouseButton.Left && button.ButtonIndex != MouseButton.Right) return;
                if (button.Pressed)
                {
                    if (TryCell(button.Position, out int x, out int y))
                    {
                        _session.PointerDown(x, y, secondary: button.ButtonIndex == MouseButton.Right);
                        Notify();
                    }
                }
                else
                {
                    _session.ReleasePointer();
                    Notify();
                }
                AcceptEvent();
                break;

            case InputEventMouseMotion motion:
                // 離しのイベントが来なかった場合の保険（ボタン状態の不一致）
                if (_session.IsDrawing
                    && !Input.IsMouseButtonPressed(MouseButton.Left)
                    && !Input.IsMouseButtonPressed(MouseButton.Right))
                {
                    _session.ReleasePointer();
                    Notify();
                }

                if (TryCell(motion.Position, out int mx, out int my))
                {
                    _hoverX = mx;
                    _hoverY = my;
                    _session.PointerMove(mx, my);
                }
                else
                {
                    _hoverX = -1;
                    _hoverY = -1;
                }
                // 移動ではキャンバスの再描画だけ。パネルの作り直しはしない。
                QueueRedraw();
                AcceptEvent();
                break;
        }
    }

    public override void _Notification(int what)
    {
        // 離しが来ない経路を全部閉じる（フォーカス喪失・隠れた・マウスが出た）。
        if (what == NotificationWMWindowFocusOut
            || what == NotificationApplicationFocusOut
            || what == NotificationVisibilityChanged
            || what == NotificationMouseExit)
        {
            // 閉じて開き直したとき、前回のセルの枠が残らないよう、マウスが出た・表示が変わったときはホバーを消す（#190）
            if (what == NotificationMouseExit || what == NotificationVisibilityChanged)
            {
                _hoverX = -1;
                _hoverY = -1;
            }
            _session?.ReleasePointer();
            QueueRedraw();
        }
    }

    private bool TryCell(Vector2 point, out int x, out int y)
    {
        Vector2 origin = Origin;
        return ArtCanvasGeometry.TryCellAt(point.X, point.Y, origin.X, origin.Y, CellSize, GridSize, out x, out y);
    }

    private void Notify()
    {
        QueueRedraw();
        _changed?.Invoke();
    }
}
