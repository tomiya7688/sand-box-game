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

    // #28 方針 (b): 上面の四角を、隣のマスの上面と境界で重なるように、各辺を 0.001 マス広げる（継ぎ目を埋める）。
    // UV と AO は変えない（UV は従来どおりセル内 0〜1 のまま、AO は VertexLevel が元の角で求める）。
    private const float TopSeamMargin = 0.001f;

    // 上面の角（0 または 1）を、外へ TopSeamOutset だけ広げた位置にする
    private static Vec3 TopSeamOutset(Vec3 c) =>
        new(c.X >= 0.5f ? 1f + TopSeamMargin : -TopSeamMargin, c.Y, c.Z >= 0.5f ? 1f + TopSeamMargin : -TopSeamMargin);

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
        var light = BlockLight.Compute(world, pos, registry, hiddenCells);
        // 未登録の ID の警告は 1 回の組み立てにつき ID ごとに 1 件
        var missingIds = new HashSet<ushort>();

        for (int y = 0; y < Chunk.Height; y++)
        for (int lz = 0; lz < Chunk.SizeXZ; lz++)
        for (int lx = 0; lx < Chunk.SizeXZ; lx++)
        {
            var id = chunk.Get(lx, y, lz);
            if (id == 0) continue;
            int wx = baseX + lx, wz = baseZ + lz;
            if (hiddenCells.Contains(new WorldPos(wx, y, wz))) continue;
            var def = registry.GetOrMissing(id);
            if (id >= registry.Count && missingIds.Add(id))
                mesh.Warnings.Add($"チャンク {pos} に未登録のブロック ID {id} があるため、代替の見た目で描きました。");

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
                foreach (var box in ShapeResolver.Resolve(world, new WorldPos(wx, y, wz), registry, hiddenCells, mesh.Warnings))
                    EmitBox(mesh, world, registry, animatedBlockIds, hiddenCells, light, box, wx, y, wz, def, artNames);
                continue;
            }

            if (animatedBlockIds.Contains(id)) continue;

            foreach (var (dx, dy, dz, corners) in Faces)
            {
                // 世界の床（y=0）の下は世界の外。底面は見えないので描かない（#294）
                if (y + dy < 0) continue;
                // 未読み込みチャンクや高さ範囲外は World が Air を返すので、面は描かれる
                var neighbor = ReadCell(world, hiddenCells, new WorldPos(wx + dx, y + dy, wz + dz));
                if (Covers(registry, animatedBlockIds, neighbor)) continue;
                // 同じ透明ブロックどうしの境目は、正の向き側の 1 枚だけ描く
                if (!def.IsOpaque && neighbor == id && dx + dy + dz < 0) continue;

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
                    var p = dy == 1 ? TopSeamOutset(c) : c;
                    mesh.Vertices.Add(new Vec3(wx + p.X, y + p.Y, wz + p.Z));
                    mesh.Colors.Add(AmbientOcclusion.Apply(art ? ArtWhite : def.Color, levels[i]));
                    mesh.Uvs.Add(TextureAtlasLayout.CellUvFor(texture, artNames, SideArtU(art, dy, CornerUvs[i].U), SideArtV(art, dy, CornerUvs[i].V)));
                }
                var indices = IndicesFor(mesh, def);
                if (AmbientOcclusion.UseDefaultSplit(levels[0], levels[1], levels[2], levels[3]))
                    indices.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                else
                    indices.AddRange(new[] { start + 1, start + 2, start + 3, start + 1, start + 3, start });

                // 光る面: 面が向くマスの明るさ。光源そのものの面は、その光の強さで光る
                int level = def.Light > 0 ? def.Light : light.At(new WorldPos(wx + dx, y + dy, wz + dz));
                EmitGlow(mesh, def, level, start, normal);
            }
        }
        return mesh;
    }

    // 光る面を元の面から外へ浮かせる量（同じ深さで重なってちらつくのを防ぐ）
    private const float GlowOffset = 0.002f;

    /// <summary>
    /// 直前に足した面（頂点 start から 4 つ）が明るさ level を受けるなら、加算で重ねる面を足す。
    /// 半透明の面は、加算すると向こうが見えなくなるので足さない。
    /// </summary>
    private static void EmitGlow(MeshData mesh, BlockDefinition def, int level, int start, Vec3 normal)
    {
        if (level <= 0 || def.IsTranslucent) return;
        var glow = mesh.Glow;
        int first = glow.Vertices.Count;
        for (int i = 0; i < 4; i++)
        {
            var v = mesh.Vertices[start + i];
            glow.Vertices.Add(new Vec3(v.X + normal.X * GlowOffset, v.Y + normal.Y * GlowOffset, v.Z + normal.Z * GlowOffset));
            glow.Colors.Add(BlockLight.Tint(mesh.Colors[start + i], level));
            glow.Uvs.Add(mesh.Uvs[start + i]);
        }
        glow.Indices.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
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

    /// <summary>
    /// 隣の面を完全に覆えるのは、不透明・形なし・非アニメ・液体でないブロックだけ。
    /// 液体は固体のメッシュに入らず水のサーフェスへ出るため、不透明でも隣の固体の面を隠してはいけない（#182）。
    /// </summary>
    private static bool Covers(BlockRegistry registry, IReadOnlySet<ushort> animatedBlockIds, ushort id)
    {
        var d = registry.GetOrMissing(id);
        return d.IsOpaque && d.Shape is null && !d.Liquid && !animatedBlockIds.Contains(id);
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
        ushort aboveId = ReadCell(world, hiddenCells, new WorldPos(wx, y + 1, wz));
        bool aboveSame = aboveId == id;
        // #182 の境目: 上に別の（アニメーションしない）液体があるとき、その下面がこの境目を描く。上面の高さは 1.0 まで伸ばす
        bool aboveWater = aboveId != 0 && registry.GetOrMissing(aboveId).Liquid && !animatedBlockIds.Contains(aboveId);
        bool aboveJoins = aboveSame || aboveWater;
        ushort belowId = ReadCell(world, hiddenCells, new WorldPos(wx, y - 1, wz));
        bool belowOtherWater = belowId != id && belowId != 0 && registry.GetOrMissing(belowId).Liquid && !animatedBlockIds.Contains(belowId);

        foreach (var (dx, dy, dz, corners) in Faces)
        {
            // 下面は、下が別の液体のときだけ出す（その境目を、上の液体の下面が塞ぐ）
            if (dy == -1 && !belowOtherWater) continue;
            var neighbor = ReadCell(world, hiddenCells, new WorldPos(wx + dx, y + dy, wz + dz));
            if (dy == 1)
            {
                // アニメーションする液体は水として描かれないので、上の面を省いてはいけない（#489）
                if (neighbor != 0 && ((registry.GetOrMissing(neighbor).Liquid && !animatedBlockIds.Contains(neighbor)) || Covers(registry, animatedBlockIds, neighbor))) continue;
            }
            else if (neighbor == id || Covers(registry, animatedBlockIds, neighbor))
            {
                continue;
            }

            int start = water.Vertices.Count;
            var normal = new Vec3(dx, dy, dz);
            // #62: 上面だけ、固体に接する辺のビットを持つ（泡の線をシェーダが辺からの距離で出す）
            int edgeMask = dy == 1 ? SolidEdgeMask(world, registry, hiddenCells, wx, y, wz) : 0;
            for (int i = 0; i < 4; i++)
            {
                var c = corners[i];
                // 下端（Y=0）は y のまま。上端は、上に液体が連なるなら y+1.0、そうでなければ y+0.875
                float top = c.Y == 0f ? 0f : (aboveJoins ? 1f : WaterSurface);
                // 岸は頂点を囲む 4 ブロックを、水ブロックと同じ層（y）で数える
                // 頂点の属する層で岸を数える（#17）。重なる水の境目は、上下の水が同じ層を読むので振幅が一致する。
                int layer = c.Y == 0f ? y : (aboveJoins ? y + 1 : y);
                float shore = ShoreOf(world, registry, animatedBlockIds, hiddenCells, wx + (int)c.X, layer, wz + (int)c.Z);
                // 石の上に接する水の下端は波で持ち上げない（持ち上げると底に隙間が出る）（#17）。別の液体の上に乗る下端は、上の水の上面と振幅を合わせる
                bool fixedBottom = c.Y == 0f && belowId != id && !belowOtherWater;
                float amp = fixedBottom ? 0f : 1f - 0.6f * shore;
                water.Vertices.Add(new Vec3(wx + c.X, y + top, wz + c.Z));
                water.Normals.Add(normal);
                water.Data.Add(new WaterVertex(depth / (float)MaxWaterDepth, shore, amp, edgeMask, c.X, c.Z));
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
    /// 水の上面（層 y、水平の位置 wx, wz）で、固体（液体でない不透明ブロック）に接する辺のビット（WaterEdge の和）。
    /// 辺の向こうの隣が固体なら立てる。
    /// </summary>
    private static int SolidEdgeMask(World world, BlockRegistry registry, IReadOnlySet<WorldPos> hiddenCells, int wx, int y, int wz)
    {
        int mask = 0;
        if (IsSolidCell(world, registry, hiddenCells, wx - 1, y, wz)) mask |= WaterEdge.West;
        if (IsSolidCell(world, registry, hiddenCells, wx + 1, y, wz)) mask |= WaterEdge.East;
        if (IsSolidCell(world, registry, hiddenCells, wx, y, wz - 1)) mask |= WaterEdge.North;
        if (IsSolidCell(world, registry, hiddenCells, wx, y, wz + 1)) mask |= WaterEdge.South;
        return mask;
    }

    /// <summary>液体でない不透明ブロックなら true（岸の数え方と同じ「固体」）。</summary>
    private static bool IsSolidCell(World world, BlockRegistry registry, IReadOnlySet<WorldPos> hiddenCells, int x, int y, int z)
    {
        var d = registry.GetOrMissing(ReadCell(world, hiddenCells, new WorldPos(x, y, z)));
        return d.IsOpaque && !d.Liquid;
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
            var d = registry.GetOrMissing(cell);
            if (d.IsOpaque && !d.Liquid) n++;
        }
        return n / 4f;
    }

    /// <summary>ブロックの面のインデックスを足す先（半透明は別のサーフェス）。</summary>
    private static List<int> IndicesFor(MeshData mesh, BlockDefinition def) =>
        def.IsTranslucent ? mesh.TranslucentIndices : mesh.Indices;

    /// <summary>法線の y 成分から面の種類を決める（dy &gt; 0 が上、dy &lt; 0 が下、それ以外が側面）。</summary>
    private static BlockFace FaceOf(int dy) => dy > 0 ? BlockFace.Top : dy < 0 ? BlockFace.Bottom : BlockFace.Side;

    private static void EmitBox(MeshData mesh, World world, BlockRegistry registry, IReadOnlySet<ushort> animatedBlockIds,
        IReadOnlySet<WorldPos> hiddenCells, BlockLight light, Box box, int wx, int y, int wz, BlockDefinition def,
        IReadOnlyList<string> artNames)
    {
        foreach (var (dx, dy, dz, corners) in Faces)
        {
            // 箱の面がブロック境界にあるときだけ、隣が覆っていれば省く
            bool onBoundary =
                (dx == 1 && box.Max.X >= 1f) || (dx == -1 && box.Min.X <= 0f) ||
                (dy == 1 && box.Max.Y >= 1f) || (dy == -1 && box.Min.Y <= 0f) ||
                (dz == 1 && box.Max.Z >= 1f) || (dz == -1 && box.Min.Z <= 0f);
            // 世界の床の下は世界の外（#294）
            if (y + dy < 0) continue;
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
            IndicesFor(mesh, def).AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });

            // ブロックの内側の面は自分のマス、境界の面は向くマスの明るさ
            int level = def.Light > 0 ? def.Light
                : light.At(onBoundary ? new WorldPos(wx + dx, y + dy, wz + dz) : new WorldPos(wx, y, wz));
            EmitGlow(mesh, def, level, start, normal);
        }
    }
}
