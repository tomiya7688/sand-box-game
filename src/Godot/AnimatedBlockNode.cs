using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>メッシュから外した動くブロック 1 つを描くノード。時刻を進め、キーフレームの姿勢を反映する。</summary>
public partial class AnimatedBlockNode : Node3D
{
    private AnimationDefinition? _def;
    private float _time;
    private Vector3 _origin;

    /// <summary>ブロックの中心を原点にした 1 辺 1 の箱を作る。見た目は最小限。</summary>
    public void Setup(WorldPos pos, Color32 color)
    {
        _origin = new Vector3(pos.X + 0.5f, pos.Y + 0.5f, pos.Z + 0.5f);
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = Vector3.One },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(color.R / 255f, color.G / 255f, color.B / 255f) },
        });
        Transform = new Transform3D(Basis.Identity, _origin);
    }

    /// <summary>再生するアニメーションを切り替える。同じ定義なら続行し、別の定義なら先頭から。</summary>
    public void Play(AnimationDefinition def)
    {
        if (ReferenceEquals(_def, def)) return;
        _def = def;
        _time = 0f;
        Apply();
    }

    public override void _Process(double delta)
    {
        if (_def is null) return;
        _time += (float)delta;
        Apply();
    }

    private void Apply() => Transform = KeyframePlayer.Evaluate(_def!, _time, _origin);
}
