namespace SandBox.Core;

/// <summary>チャンクのブロック配列から、隣接面カリング済みのメッシュデータを作る。</summary>
public sealed class ChunkMesher
{
    // 各面: 隣の方向と、反時計回り（外側から見て）の4頂点オフセット
    private static readonly (int Dx, int Dy, int Dz, Vec3[] Corners)[] Faces =
    {
        (1, 0, 0, new[] { new Vec3(1, 0, 0), new Vec3(1, 1, 0), new Vec3(1, 1, 1), new Vec3(1, 0, 1) }),
        (-1, 0, 0, new[] { new Vec3(0, 0, 1), new Vec3(0, 1, 1), new Vec3(0, 1, 0), new Vec3(0, 0, 0) }),
        (0, 1, 0, new[] { new Vec3(0, 1, 0), new Vec3(0, 1, 1), new Vec3(1, 1, 1), new Vec3(1, 1, 0) }),
        (0, -1, 0, new[] { new Vec3(0, 0, 1), new Vec3(0, 0, 0), new Vec3(1, 0, 0), new Vec3(1, 0, 1) }),
        (0, 0, 1, new[] { new Vec3(1, 0, 1), new Vec3(1, 1, 1), new Vec3(0, 1, 1), new Vec3(0, 0, 1) }),
        (0, 0, -1, new[] { new Vec3(0, 0, 0), new Vec3(0, 1, 0), new Vec3(1, 1, 0), new Vec3(1, 0, 0) }),
    };

    public MeshData Build(World world, ChunkPos pos, BlockRegistry registry) =>
        Build(world, pos, registry, EmptyIds);

    private static readonly IReadOnlySet<ushort> EmptyIds = new HashSet<ushort>();

    /// <summary>
    /// animatedBlockIds のブロックは面を出さない（AnimatedBlockNode が描く）。
    /// 動くブロックは隣の面を隠さない（不透明扱いにしない）。
    /// </summary>
    public MeshData Build(World world, ChunkPos pos, BlockRegistry registry, IReadOnlySet<ushort> animatedBlockIds)
    {
        var mesh = new MeshData();
        var chunk = world.GetChunk(pos);
        if (chunk is null) return mesh;

        int baseX = pos.CX * Chunk.SizeXZ;
        int baseZ = pos.CZ * Chunk.SizeXZ;

        for (int y = 0; y < Chunk.Height; y++)
        for (int lz = 0; lz < Chunk.SizeXZ; lz++)
        for (int lx = 0; lx < Chunk.SizeXZ; lx++)
        {
            var id = chunk.Get(lx, y, lz);
            if (id == 0) continue;
            var def = registry.Get(id);
            int wx = baseX + lx, wz = baseZ + lz;

            // 形のあるブロックは不透明かどうかに関わらず、箱ごとに面を出す
            if (def.Shape is not null)
            {
                if (animatedBlockIds.Contains(id)) continue;
                foreach (var box in ShapeResolver.Resolve(world, new WorldPos(wx, y, wz), registry))
                    EmitBox(mesh, world, registry, animatedBlockIds, box, wx, y, wz, def.Color);
                continue;
            }

            if (!def.IsOpaque || animatedBlockIds.Contains(id)) continue;

            foreach (var (dx, dy, dz, corners) in Faces)
            {
                // 未読込チャンクや高さ範囲外は World が Air を返すので、面は描かれる
                var neighbor = world.GetBlock(new WorldPos(wx + dx, y + dy, wz + dz));
                if (Covers(registry, animatedBlockIds, neighbor)) continue;

                int start = mesh.Vertices.Count;
                // 法線は面の外向き方向（隣を調べた方向）そのもの
                var normal = new Vec3(dx, dy, dz);
                foreach (var c in corners)
                {
                    mesh.Normals.Add(normal);
                    mesh.Vertices.Add(new Vec3(wx + c.X, y + c.Y, wz + c.Z));
                    mesh.Colors.Add(def.Color);
                }
                mesh.Indices.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }
        }
        return mesh;
    }

    /// <summary>隣の面を完全に覆えるのは、不透明・形なし・非アニメのブロックだけ。</summary>
    private static bool Covers(BlockRegistry registry, IReadOnlySet<ushort> animatedBlockIds, ushort id)
    {
        var d = registry.Get(id);
        return d.IsOpaque && d.Shape is null && !animatedBlockIds.Contains(id);
    }

    private static void EmitBox(MeshData mesh, World world, BlockRegistry registry, IReadOnlySet<ushort> animatedBlockIds,
        Box box, int wx, int y, int wz, Color32 color)
    {
        foreach (var (dx, dy, dz, corners) in Faces)
        {
            // 箱の面がブロック境界にあるときだけ、隣が覆っていれば省く
            bool onBoundary =
                (dx == 1 && box.Max.X >= 1f) || (dx == -1 && box.Min.X <= 0f) ||
                (dy == 1 && box.Max.Y >= 1f) || (dy == -1 && box.Min.Y <= 0f) ||
                (dz == 1 && box.Max.Z >= 1f) || (dz == -1 && box.Min.Z <= 0f);
            if (onBoundary && Covers(registry, animatedBlockIds, world.GetBlock(new WorldPos(wx + dx, y + dy, wz + dz)))) continue;

            int start = mesh.Vertices.Count;
            var normal = new Vec3(dx, dy, dz);
            foreach (var c in corners)
            {
                mesh.Normals.Add(normal);
                mesh.Vertices.Add(new Vec3(
                    wx + box.Min.X + c.X * (box.Max.X - box.Min.X),
                    y + box.Min.Y + c.Y * (box.Max.Y - box.Min.Y),
                    wz + box.Min.Z + c.Z * (box.Max.Z - box.Min.Z)));
                mesh.Colors.Add(color);
            }
            mesh.Indices.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }
    }
}
