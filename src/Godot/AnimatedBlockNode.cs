using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>メッシュから外した動くブロック 1 つを描くノード。時刻を進め、キーフレームの姿勢を反映する。</summary>
public partial class AnimatedBlockNode : Node3D
{
    private AnimationDefinition? _def;
    private float _time;
    private Vector3 _center;
    private Facing _facing;

    /// <summary>
    /// ブロックの中心を原点に、parts を北向き基準のまま BoxMesh で並べる。parts が空なら 1×1×1 の箱 1 つ。
    /// 向きはノードの Transform で回す。
    /// </summary>
    public void Setup(WorldPos pos, Color32 color, IReadOnlyList<Box> parts, Facing facing)
    {
        _center = new Vector3(pos.X + 0.5f, pos.Y + 0.5f, pos.Z + 0.5f);
        _facing = facing;
        var material = new StandardMaterial3D { AlbedoColor = new Color(color.R / 255f, color.G / 255f, color.B / 255f) };
        if (parts.Count == 0)
        {
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = Vector3.One }, MaterialOverride = material });
        }
        else
        {
            foreach (var b in parts)
            {
                var size = new Vector3(b.Max.X - b.Min.X, b.Max.Y - b.Min.Y, b.Max.Z - b.Min.Z);
                var mid = new Vector3((b.Min.X + b.Max.X) / 2f - 0.5f, (b.Min.Y + b.Max.Y) / 2f - 0.5f, (b.Min.Z + b.Max.Z) / 2f - 0.5f);
                AddChild(new MeshInstance3D
                {
                    Mesh = new BoxMesh { Size = size },
                    MaterialOverride = material,
                    Position = mid,
                });
            }
        }
        Transform = KeyframePlayer.Rest(_center, _facing);
    }

    /// <summary>再生するアニメーションを切り替える。同じ定義なら続行し、別の定義なら startSeconds から。</summary>
    public void Play(AnimationDefinition def, float startSeconds)
    {
        if (ReferenceEquals(_def, def)) return;
        _def = def;
        _time = startSeconds;
        Apply();
    }

    public override void _Process(double delta)
    {
        if (_def is null) return;
        _time += (float)delta;
        Apply();
    }

    private void Apply() => Transform = KeyframePlayer.Evaluate(_def!, _time, _center, _facing);
}
