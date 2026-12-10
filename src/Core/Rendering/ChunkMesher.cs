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
            if (!def.IsOpaque || animatedBlockIds.Contains(id)) continue;

            int wx = baseX + lx, wz = baseZ + lz;
            foreach (var (dx, dy, dz, corners) in Faces)
            {
                // 未読込チャンクや高さ範囲外は World が Air を返すので、面は描かれる
                var neighbor = world.GetBlock(new WorldPos(wx + dx, y + dy, wz + dz));
                if (registry.Get(neighbor).IsOpaque && !animatedBlockIds.Contains(neighbor)) continue;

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
}
