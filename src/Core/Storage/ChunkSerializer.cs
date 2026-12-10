using System.IO.Compression;
using System.Text;

namespace SandBox.Core;

/// <summary>チャンクのバイナリ形式（SBCH v1）への変換。</summary>
public class ChunkSerializer
{
    private static readonly byte[] Magic = "SBCH"u8.ToArray();
    private const byte Version = 1;
    private const int BlockCount = Chunk.SizeXZ * Chunk.Height * Chunk.SizeXZ;

    public byte[] Serialize(Chunk chunk, BlockRegistry registry)
    {
        // 使用されているIDだけを辞書に入れ、ブロック配列は辞書インデックスで書く
        var indexById = new Dictionary<ushort, ushort>();
        var names = new List<string>();
        var indices = new ushort[BlockCount];
        int i = 0;
        for (int y = 0; y < Chunk.Height; y++)
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        {
            var id = chunk.Get(x, y, z);
            if (!indexById.TryGetValue(id, out var idx))
            {
                idx = (ushort)names.Count;
                indexById[id] = idx;
                names.Add(registry.Get(id).Name);
            }
            indices[i++] = idx;
        }

        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
        {
            w.Write(Magic);
            w.Write(Version);
            w.Write(chunk.Pos.CX);
            w.Write(chunk.Pos.CZ);
            w.Write(names.Count);
            foreach (var n in names) w.Write(n);
        }
        using (var gz = new GZipStream(ms, CompressionLevel.Optimal, leaveOpen: true))
        using (var w = new BinaryWriter(gz))
        {
            foreach (var idx in indices) w.Write(idx);
        }
        return ms.ToArray();
    }

    /// <summary>例外は外へ投げず、読めない場合は Corrupt = true を返す。</summary>
    public LoadResult Deserialize(byte[] data, ChunkPos expected, BlockRegistry registry)
    {
        try
        {
            using var ms = new MemoryStream(data);
            using var r = new BinaryReader(ms, Encoding.UTF8, leaveOpen: true);

            if (!r.ReadBytes(Magic.Length).AsSpan().SequenceEqual(Magic)) return Corrupt();
            if (r.ReadByte() != Version) return Corrupt();
            var pos = new ChunkPos(r.ReadInt32(), r.ReadInt32());
            if (pos != expected) return Corrupt();

            int count = r.ReadInt32();
            if (count < 0 || count > ushort.MaxValue + 1) return Corrupt();

            // 辞書インデックス → 現在のID。未知の名前は Air にして警告を1回だけ出す
            var warnings = new List<string>();
            var idByIndex = new ushort[count];
            for (int k = 0; k < count; k++)
            {
                var name = r.ReadString();
                if (registry.TryIdOf(name, out var id)) idByIndex[k] = id;
                else
                {
                    idByIndex[k] = 0;
                    warnings.Add($"未登録のブロック名を Air として読み込みました: {name}");
                }
            }

            var chunk = new Chunk(pos);
            using var gz = new GZipStream(ms, CompressionMode.Decompress, leaveOpen: true);
            var raw = new byte[BlockCount * 2];
            gz.ReadExactly(raw);
            // 余計なデータが続く場合も破損とみなす
            if (gz.ReadByte() != -1) return Corrupt();

            int i = 0;
            for (int y = 0; y < Chunk.Height; y++)
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++, i += 2)
            {
                int idx = raw[i] | (raw[i + 1] << 8);
                if (idx >= count) return Corrupt();
                chunk.Set(x, y, z, idByIndex[idx]);
            }

            // 読込直後は保存済みの状態。再メッシュは必要
            chunk.SaveDirty = false;
            return new LoadResult(chunk, warnings, false);
        }
        catch (Exception)
        {
            return Corrupt();
        }
    }

    private static LoadResult Corrupt() => new(null, Array.Empty<string>(), true);
}
