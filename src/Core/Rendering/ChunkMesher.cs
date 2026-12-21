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

    // 面の 4 頂点に対応するセル内 UV（Faces の頂点順と同じ並び）
    private static readonly (float U, float V)[] CornerUvs = { (0, 0), (0, 1), (1, 1), (1, 0) };

    // 絵は上から描かれている（V 小 = 画像の上）。面ごとの絵（Faces）を持つブロックの側面だけ、U と V の両方を反転する。
    // V は、ブロックの上端が画像の上になるように。U は、外から見て絵が左右反転せず正しく見えるように（#20 では V だけ反転していたため、側面が左右に鏡写しになっていた）。
    // Texture 1 つだけのブロックは従来どおりの UV のまま
    private static float SideArtU(bool art, int dy, float u) => art && dy == 0 ? 1f - u : u;
    private static float SideArtV(bool art, int dy, float v) => art && dy == 0 ? 1f - v : v;

    private static readonly Color32 ArtWhite = new(255, 255, 255);

    private static readonly IReadOnlySet<ushort> EmptyIds = new HashSet<ushort>();
    private static readonly IReadOnlySet<WorldPos> EmptyCells = new HashSet<WorldPos>();

    public MeshData Build(World world, ChunkPos pos, BlockRegistry registry) =>
        Build(world, pos, registry, EmptyIds, EmptyCells);

    /// <summary>
    /// animatedBlockIds のブロックは面を出さない（AnimatedBlockNode が描く）。
    /// 動くブロックは隣の面を隠さない（不透明扱いにしない）。
    /// </summary>
    public MeshData Build(World world, ChunkPos pos, BlockRegistry registry, IReadOnlySet<ushort> animatedBlockIds) =>
        Build(world, pos, registry, animatedBlockIds, EmptyCells);

    /// <summary>
    /// hiddenCells のマスは面を出さず、隣の面の判定と AO の読み取りでも空気として扱う
    /// （動いている最中のブロックを静的メッシュに描かないため）。
    /// </summary>
    public MeshData Build(World world, ChunkPos pos, BlockRegistry registry, IReadOnlySet<ushort> animatedBlockIds,
        IReadOnlySet<WorldPos> hiddenCells)
    {
        var mesh = new MeshData();
        // 絵の升の並びは登録簿が持つ名前表（atlas と同じ並び）
        var artNames = registry.ArtTextureNames;
        var chunk = world.GetChunk(pos);
        if (chunk is null) return mesh;

        int baseX = pos.CX * Chunk.SizeXZ;
        int baseZ = pos.CZ * Chunk.SizeXZ;

        // 実験用（草の横線の切り分け）。通常の起動では環境変数は未設定。
        var mergedTop = TopMergeExp ? MergeTopLayers(world, chunk, registry, animatedBlockIds, hiddenCells, baseX, baseZ, artNames, mesh) : EmptyLayers;

        for (int y = 0; y < Chunk.Height; y++)
        for (int lz = 0; lz < Chunk.SizeXZ; lz++)
        for (int lx = 0; lx < Chunk.SizeXZ; lx++)
        {
            var id = chunk.Get(lx, y, lz);
            if (id == 0) continue;
            int wx = baseX + lx, wz = baseZ + lz;
            if (hiddenCells.Contains(new WorldPos(wx, y, wz))) continue;
            var def = registry.Get(id);

            // 液体は固体のメッシュに入れず、水のサーフェスへ出す（形・不透明の分岐より前）
            if (def.Liquid)
            {
                if (!animatedBlockIds.Contains(id))
                    EmitWater(mesh.Water, world, registry, animatedBlockIds, hiddenCells, id, wx, y, wz);
                continue;
            }

            // 形のあるブロックは不透明かどうかに関わらず、箱ごとに面を出す
            if (def.Shape is not null)
            {
                if (animatedBlockIds.Contains(id)) continue;
                foreach (var box in ShapeResolver.Resolve(world, new WorldPos(wx, y, wz), registry, hiddenCells))
                    EmitBox(mesh, world, registry, animatedBlockIds, hiddenCells, box, wx, y, wz, def, artNames);
                continue;
            }

            if (!def.IsOpaque || animatedBlockIds.Contains(id)) continue;

            foreach (var (dx, dy, dz, corners) in Faces)
            {
                // 層を 1 枚にまとめた上面は、ここでは出さない
                if (dy == 1 && mergedTop[y] == id) continue;
                // 未読込チャンクや高さ範囲外は World が Air を返すので、面は描かれる
                var neighbor = ReadCell(world, hiddenCells, new WorldPos(wx + dx, y + dy, wz + dz));
                if (Covers(registry, animatedBlockIds, neighbor)) continue;

                // 面の向きで絵（texture）を選ぶ。絵の面は白 × AO（色は絵そのもの）、それ以外はブロック色 × AO
                var face = FaceOf(dy);
                var texture = def.TextureFor(face);
                bool art = def.IsArtFor(face);

                int start = mesh.Vertices.Count;
                // 法線は面の外向き方向（隣を調べた方向）そのもの
                var normal = new Vec3(dx, dy, dz);
                var levels = new int[4];
                for (int i = 0; i < 4; i++)
                {
                    var c = corners[i];
                    levels[i] = VertexLevel(world, registry, animatedBlockIds, hiddenCells, wx, y, wz, dx, dy, dz, c);
                    mesh.Normals.Add(normal);
                    mesh.Vertices.Add(new Vec3(wx + c.X, y + c.Y, wz + c.Z));
                    mesh.Colors.Add(AmbientOcclusion.Apply(art ? ArtWhite : def.Color, levels[i]));
                    mesh.Uvs.Add(TextureAtlasLayout.CellUvFor(texture, artNames, SideArtU(art, dy, CornerUvs[i].U), SideArtV(art, dy, CornerUvs[i].V)));
                }
                if (AmbientOcclusion.UseDefaultSplit(levels[0], levels[1], levels[2], levels[3]))
                    mesh.Indices.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                else
                    mesh.Indices.AddRange(new[] { start + 1, start + 2, start + 3, start + 1, start + 3, start });
            }
        }
        return mesh;
    }

    // 実験用。層ごとに 1 枚にまとめた上面の id（0 は、まとめていない）
    private static readonly bool TopMergeExp = System.Environment.GetEnvironmentVariable("SANDBOX_TOP_MERGE_EXP") == "1";
    private static readonly ushort[] EmptyLayers = new ushort[Chunk.Height];

    /// <summary>
    /// 層（y）の全 256 マスが同じ plain 全ブロックで、その上がすべて覆われていない層だけ、上面を 1 枚の四角形にまとめる。
    /// 戻り値は層ごとの id（まとめていない層は 0）。
    /// </summary>
    private static ushort[] MergeTopLayers(World world, Chunk chunk, BlockRegistry registry, IReadOnlySet<ushort> animatedBlockIds,
        IReadOnlySet<WorldPos> hiddenCells, int baseX, int baseZ, IReadOnlyList<string> artNames, MeshData mesh)
    {
        var merged = new ushort[Chunk.Height];
        for (int y = 0; y < Chunk.Height; y++)
        {
            var id = chunk.Get(0, y, 0);
            if (id == 0) continue;
            var def = registry.Get(id);
            if (def.Shape is not null || def.Liquid || !def.IsOpaque || animatedBlockIds.Contains(id)) continue;

            bool uniform = true;
            for (int lz = 0; lz < Chunk.SizeXZ && uniform; lz++)
            for (int lx = 0; lx < Chunk.SizeXZ && uniform; lx++)
            {
                int wx = baseX + lx, wz = baseZ + lz;
                if (chunk.Get(lx, y, lz) != id || hiddenCells.Contains(new WorldPos(wx, y, wz))
                    || Covers(registry, animatedBlockIds, ReadCell(world, hiddenCells, new WorldPos(wx, y + 1, wz))))
                    uniform = false;
            }
            if (!uniform) continue;

            merged[y] = id;
            EmitMergedTop(mesh, world, registry, animatedBlockIds, hiddenCells, id, def, y, baseX, baseZ, artNames);
        }
        return merged;
    }

    /// <summary>層全体の上面を 1 枚の四角形として出す（頂点順・UV・AO は通常の上面と同じ作り）。</summary>
    private static void EmitMergedTop(MeshData mesh, World world, BlockRegistry registry, IReadOnlySet<ushort> animatedBlockIds,
        IReadOnlySet<WorldPos> hiddenCells, ushort id, BlockDefinition def, int y, int baseX, int baseZ, IReadOnlyList<string> artNames)
    {
        var face = BlockFace.Top;
        var texture = def.TextureFor(face);
        bool art = def.IsArtFor(face);
        int start = mesh.Vertices.Count;
        var normal = new Vec3(0, 1, 0);
        var levels = new int[4];
        for (int i = 0; i < 4; i++)
        {
            var c = Faces[2].Corners[i];
            int cellX = c.X >= 0.5f ? Chunk.SizeXZ - 1 : 0;
            int cellZ = c.Z >= 0.5f ? Chunk.SizeXZ - 1 : 0;
            levels[i] = VertexLevel(world, registry, animatedBlockIds, hiddenCells, baseX + cellX, y, baseZ + cellZ, 0, 1, 0, c);
            mesh.Normals.Add(normal);
            mesh.Vertices.Add(new Vec3(baseX + c.X * Chunk.SizeXZ, y + c.Y, baseZ + c.Z * Chunk.SizeXZ));
            mesh.Colors.Add(AmbientOcclusion.Apply(art ? ArtWhite : def.Color, levels[i]));
            mesh.Uvs.Add(TextureAtlasLayout.CellUvFor(texture, artNames, SideArtU(art, 1, CornerUvs[i].U), SideArtV(art, 1, CornerUvs[i].V)));
        }
        if (AmbientOcclusion.UseDefaultSplit(levels[0], levels[1], levels[2], levels[3]))
            mesh.Indices.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        else
            mesh.Indices.AddRange(new[] { start + 1, start + 2, start + 3, start + 1, start + 3, start });
    }

    /// <summary>
    /// 面 (dx,dy,dz) の頂点 corner（頂点オフセット 0/1）の AO level。
    /// 法線以外の 2 軸 u, v について、corner が 1 なら +1、0 なら -1 の向きの 3 ブロックを調べる。
    /// </summary>
    private static int VertexLevel(World world, BlockRegistry registry, IReadOnlySet<ushort> animated,
        IReadOnlySet<WorldPos> hiddenCells, int wx, int y, int wz, int dx, int dy, int dz, Vec3 corner)
    {
        int bx = wx + dx, by = y + dy, bz = wz + dz;
        // 法線軸でない 2 軸の接線方向 (ux,uy,uz) と (vx,vy,vz)
        int ux = 0, uy = 0, uz = 0, vx = 0, vy = 0, vz = 0;
        if (dx != 0)
        {
            uy = corner.Y >= 0.5f ? 1 : -1;
            vz = corner.Z >= 0.5f ? 1 : -1;
        }
        else if (dy != 0)
        {
            ux = corner.X >= 0.5f ? 1 : -1;
            vz = corner.Z >= 0.5f ? 1 : -1;
        }
        else
        {
            ux = corner.X >= 0.5f ? 1 : -1;
            vy = corner.Y >= 0.5f ? 1 : -1;
        }

        bool side1 = Covers(registry, animated, ReadCell(world, hiddenCells, new WorldPos(bx + ux, by + uy, bz + uz)));
        bool side2 = Covers(registry, animated, ReadCell(world, hiddenCells, new WorldPos(bx + vx, by + vy, bz + vz)));
        bool cornerB = Covers(registry, animated,
            ReadCell(world, hiddenCells, new WorldPos(bx + ux + vx, by + uy + vy, bz + uz + vz)));
        return AmbientOcclusion.Level(side1, side2, cornerB);
    }

    /// <summary>
    /// メッシャーがワールドを読む唯一の入口。隠すマスは空気（0）として返す。
    /// </summary>
    private static ushort ReadCell(World world, IReadOnlySet<WorldPos> hiddenCells, WorldPos p) =>
        hiddenCells.Contains(p) ? (ushort)0 : world.GetBlock(p);

    /// <summary>隣の面を完全に覆えるのは、不透明・形なし・非アニメのブロックだけ。</summary>
    private static bool Covers(BlockRegistry registry, IReadOnlySet<ushort> animatedBlockIds, ushort id)
    {
        var d = registry.Get(id);
        return d.IsOpaque && d.Shape is null && !animatedBlockIds.Contains(id);
    }

    /// <summary>水の上面の高さ（ブロック内の y）。連なる水の側面の上端だけ 1.0 まで伸びる。</summary>
    private const float WaterSurface = 0.875f;

    /// <summary>深さを数える上限（ブロック数）。</summary>
    private const int MaxWaterDepth = 8;

    /// <summary>
    /// 液体ブロック 1 つの面を水メッシュへ出す。
    /// 上面は上が空気か、液体でも覆うブロックでもない透過ブロックのとき。
    /// 側面は隣が覆うブロックでなく、同じ液体でもないとき。下面は出さない。
    /// </summary>
    private static void EmitWater(WaterMeshData water, World world, BlockRegistry registry,
        IReadOnlySet<ushort> animatedBlockIds, IReadOnlySet<WorldPos> hiddenCells, ushort id, int wx, int y, int wz)
    {
        int depth = WaterDepth(world, hiddenCells, id, wx, y, wz);
        bool aboveSame = ReadCell(world, hiddenCells, new WorldPos(wx, y + 1, wz)) == id;

        foreach (var (dx, dy, dz, corners) in Faces)
        {
            if (dy == -1) continue;
            var neighbor = ReadCell(world, hiddenCells, new WorldPos(wx + dx, y + dy, wz + dz));
            if (dy == 1)
            {
                if (neighbor != 0 && (registry.Get(neighbor).Liquid || Covers(registry, animatedBlockIds, neighbor))) continue;
            }
            else if (neighbor == id || Covers(registry, animatedBlockIds, neighbor))
            {
                continue;
            }

            int start = water.Vertices.Count;
            var normal = new Vec3(dx, dy, dz);
            for (int i = 0; i < 4; i++)
            {
                var c = corners[i];
                // 下端（Y=0）は y のまま。上端は、上に同じ液体が連なるなら y+1.0、そうでなければ y+0.875
                float top = c.Y == 0f ? 0f : (aboveSame ? 1f : WaterSurface);
                // 岸は頂点を囲む 4 ブロックを、水ブロックと同じ層（y）で数える
                // 頂点の属する層で岸を数える（#17）。重なる水の境目は、上下の水が同じ層を読むので振幅が一致する。
                int layer = c.Y == 0f ? y : (aboveSame ? y + 1 : y);
                float shore = ShoreOf(world, registry, animatedBlockIds, hiddenCells, wx + (int)c.X, layer, wz + (int)c.Z);
                // 石の上に接する水の下端は波で持ち上げない（持ち上げると底に隙間が出る）（#17）
                bool fixedBottom = c.Y == 0f && ReadCell(world, hiddenCells, new WorldPos(wx, y - 1, wz)) != id;
                float amp = fixedBottom ? 0f : 1f - 0.6f * shore;
                water.Vertices.Add(new Vec3(wx + c.X, y + top, wz + c.Z));
                water.Normals.Add(normal);
                water.Data.Add(new WaterVertex(depth / (float)MaxWaterDepth, shore, amp));
            }
            water.Indices.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }
    }

    /// <summary>id のブロックから下へ連なる同じ液体の数（自分を含む、最大 MaxWaterDepth）。</summary>
    private static int WaterDepth(World world, IReadOnlySet<WorldPos> hiddenCells, ushort id, int wx, int y, int wz)
    {
        int d = 1;
        while (d < MaxWaterDepth && ReadCell(world, hiddenCells, new WorldPos(wx, y - d, wz)) == id) d++;
        return d;
    }

    /// <summary>
    /// 格子点 (px, pz) の岸の度合い。その点を囲む水平 4 ブロック（層 y）のうち、液体でない固体の数 / 4。
    /// </summary>
    private static float ShoreOf(World world, BlockRegistry registry, IReadOnlySet<ushort> animatedBlockIds,
        IReadOnlySet<WorldPos> hiddenCells, int px, int y, int pz)
    {
        int n = 0;
        for (int dx = -1; dx <= 0; dx++)
        for (int dz = -1; dz <= 0; dz++)
        {
            var cell = ReadCell(world, hiddenCells, new WorldPos(px + dx, y, pz + dz));
            // 仕様 4.d: 液体でない不透明ブロックは形の有無を問わず岸（#18）
            var d = registry.Get(cell);
            if (d.IsOpaque && !d.Liquid) n++;
        }
        return n / 4f;
    }

    /// <summary>法線の y 成分から面の種類を決める（dy &gt; 0 が上、dy &lt; 0 が下、それ以外が側面）。</summary>
    private static BlockFace FaceOf(int dy) => dy > 0 ? BlockFace.Top : dy < 0 ? BlockFace.Bottom : BlockFace.Side;

    private static void EmitBox(MeshData mesh, World world, BlockRegistry registry, IReadOnlySet<ushort> animatedBlockIds,
        IReadOnlySet<WorldPos> hiddenCells, Box box, int wx, int y, int wz, BlockDefinition def,
        IReadOnlyList<string> artNames)
    {
        foreach (var (dx, dy, dz, corners) in Faces)
        {
            // 箱の面がブロック境界にあるときだけ、隣が覆っていれば省く
            bool onBoundary =
                (dx == 1 && box.Max.X >= 1f) || (dx == -1 && box.Min.X <= 0f) ||
                (dy == 1 && box.Max.Y >= 1f) || (dy == -1 && box.Min.Y <= 0f) ||
                (dz == 1 && box.Max.Z >= 1f) || (dz == -1 && box.Min.Z <= 0f);
            if (onBoundary && Covers(registry, animatedBlockIds,
                    ReadCell(world, hiddenCells, new WorldPos(wx + dx, y + dy, wz + dz)))) continue;

            var face = FaceOf(dy);
            var texture = def.TextureFor(face);
            bool art = def.IsArtFor(face);

            int start = mesh.Vertices.Count;
            var normal = new Vec3(dx, dy, dz);
            for (int i = 0; i < 4; i++)
            {
                var c = corners[i];
                mesh.Normals.Add(normal);
                mesh.Uvs.Add(TextureAtlasLayout.CellUvFor(texture, artNames, SideArtU(art, dy, CornerUvs[i].U), SideArtV(art, dy, CornerUvs[i].V)));
                mesh.Vertices.Add(new Vec3(
                    wx + box.Min.X + c.X * (box.Max.X - box.Min.X),
                    y + box.Min.Y + c.Y * (box.Max.Y - box.Min.Y),
                    wz + box.Min.Z + c.Z * (box.Max.Z - box.Min.Z)));
                // 形ブロックの箱は AO なし。絵の面なら白、それ以外はブロック色
                mesh.Colors.Add(art ? ArtWhite : def.Color);
            }
            mesh.Indices.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }
    }
}
