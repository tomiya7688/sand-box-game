using System.Collections.Generic;
using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>
/// 構造物を置く前の半透明の表示。置けるときは atlas の材質を半透明にし、水は単色の半透明にする。
/// 置けないときは全体を赤くし、失敗した最初のマスに赤い箱を出す（既存ブロックの中や裏でも見えるよう、深度を見ない）。
/// 形は StructureGhost（Core）が作る。位置の移動だけなら作り直さない。
/// </summary>
public partial class StructureGhostNode : Node3D
{
    private readonly List<(MeshInstance3D Part, ChunkMeshSurfaces Surfaces)> _parts = new();
    private MeshInstance3D? _failBox;
    private StandardMaterial3D? _okMaterial;
    private StandardMaterial3D? _waterMaterial;
    private StandardMaterial3D? _ngMaterial;
    private StandardMaterial3D? _failMaterial;
    private bool? _shownOk;

    public override void _Ready()
    {
        // 頂点はワールド座標（一時 World の座標）なので、この節点を位置の基準にする。親の変換の影響を受けない。
        TopLevel = true;
        Visible = false;

        _waterMaterial = GhostMaterial(new Color(0.3f, 0.6f, 1f, 0.5f));
        _ngMaterial = GhostMaterial(new Color(1f, 0.2f, 0.2f, 0.45f));
        _failMaterial = GhostMaterial(new Color(1f, 0.2f, 0.2f, 0.6f));
        _failMaterial.NoDepthTest = true;

        _failBox = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = Vector3.One * 1.02f },
            MaterialOverride = _failMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            TopLevel = true,
            Visible = false,
        };
        AddChild(_failBox);
    }

    private static StandardMaterial3D GhostMaterial(Color color) => new()
    {
        AlbedoColor = color,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
    };

    /// <summary>形を差し替える。作り直すのは選択か回転が変わったときだけ（位置の移動では呼ばない）。</summary>
    public void SetShape(IReadOnlyList<MeshData> meshes)
    {
        foreach (var (part, _) in _parts) part.QueueFree();
        _parts.Clear();
        foreach (var data in meshes)
        {
            var surfaces = MeshConverter.ToChunkMesh(data);
            if (surfaces.Mesh.GetSurfaceCount() == 0) continue;
            var part = new MeshInstance3D
            {
                Mesh = surfaces.Mesh,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(part);
            _parts.Add((part, surfaces));
        }
        _shownOk = null;
    }

    /// <summary>位置と判定を表示する。failCell は置けないときに赤い箱を出すマス（無ければ null）。</summary>
    public void Show(WorldPos origin, bool ok, WorldPos? failCell)
    {
        GlobalPosition = new Vector3(origin.X, origin.Y, origin.Z);
        if (_shownOk != ok) ApplyMaterials(ok);
        Visible = true;

        if (_failBox is null) return;
        if (!ok && failCell is { } f)
        {
            _failBox.GlobalPosition = new Vector3(f.X + 0.5f, f.Y + 0.5f, f.Z + 0.5f);
            _failBox.Visible = true;
        }
        else
        {
            _failBox.Visible = false;
        }
    }

    /// <summary>隠す。形は残すので、次に出すときに作り直さない。</summary>
    public void HideGhost()
    {
        Visible = false;
        if (_failBox is not null) _failBox.Visible = false;
    }

    /// <summary>
    /// 絵の atlas の複製（半透明）。Main が ChunkNode.Configure で材質を設定した後に、初めて作る。
    /// _Ready で作ると、設定前の仮の atlas（絵なし）を複製してしまうため、ここまで遅らせる。
    /// </summary>
    private StandardMaterial3D OkMaterial()
    {
        if (_okMaterial is not null) return _okMaterial;
        var atlas = (StandardMaterial3D)ChunkNode.SharedMaterial.Duplicate();
        atlas.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        atlas.AlbedoColor = new Color(1f, 1f, 1f, 0.5f);
        _okMaterial = atlas;
        return atlas;
    }

    private void ApplyMaterials(bool ok)
    {
        _shownOk = ok;
        foreach (var (part, s) in _parts)
        {
            if (s.SolidSurface >= 0) part.SetSurfaceOverrideMaterial(s.SolidSurface, ok ? OkMaterial() : _ngMaterial);
            if (s.TranslucentSurface >= 0) part.SetSurfaceOverrideMaterial(s.TranslucentSurface, ok ? OkMaterial() : _ngMaterial);
            // 水は頂点色が波のデータなので色に使えない。置けないときは全体を赤にする。
            if (s.WaterSurface >= 0) part.SetSurfaceOverrideMaterial(s.WaterSurface, ok ? _waterMaterial : _ngMaterial);
        }
    }
}
