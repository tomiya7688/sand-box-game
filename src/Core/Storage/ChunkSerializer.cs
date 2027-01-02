using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace SandBox.Core;

/// <summary>チャンクのバイナリ形式（SBCH v4、v1 から v3 も読める）への変換。</summary>
public class ChunkSerializer
{
    private static readonly byte[] Magic = "SBCH"u8.ToArray();
    private const byte Version = 4;
    // 看板の文字の上限（バイト数）。読み込みの確保を抑える。検査（SignText.Validate）より十分大きい
    private const int MaxSignTextBytes = 4096;
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private const int MaxStateNameBytes = BehaviorDefinition.MaxStateNameBytes;
    // 辞書のブロック名の上限（UTF-8 のバイト数）。書込と読み込みの両方で検査する（#273）
    private const int MaxBlockNameBytes = 1024;
    private const int BlockCount = Chunk.SizeXZ * Chunk.Height * Chunk.SizeXZ;

    /// <summary>
    /// チャンクをバイト列にする。形式で保存できず捨てた状態があれば、warnings に警告を足す（#142）。
    /// </summary>
    public byte[] Serialize(Chunk chunk, BlockRegistry registry, ICollection<string>? warnings = null)
    {
        // 使用されているIDだけを辞書に入れ、ブロック配列は辞書インデックスで書く
        var indexById = new Dictionary<ushort, ushort>();
        var names = new List<string>();
        var indices = new ushort[BlockCount];
        // 読み込み時に未登録の名前だった（Air として残っている）セルは、元の名前をそのまま書く（#110）
        var indexByUnknownName = new Dictionary<string, ushort>();
        var missingFacings = new List<KeyValuePair<int, Facing>>();
        int i = 0;
        for (int y = 0; y < Chunk.Height; y++)
        for (int z = 0; z < Chunk.SizeXZ; z++)
        for (int x = 0; x < Chunk.SizeXZ; x++)
        {
            if (chunk.UnknownNames.TryGetValue(i, out var unknownName))
            {
                if (!indexByUnknownName.TryGetValue(unknownName, out var uidx))
                {
                    uidx = (ushort)names.Count;
                    indexByUnknownName[unknownName] = uidx;
                    names.Add(unknownName);
                }
                indices[i++] = uidx;
                continue;
            }
            var id = chunk.Get(x, y, z);
            if (!indexById.TryGetValue(id, out var idx))
            {
                idx = (ushort)names.Count;
                // Chunk.Get は生の値を返すので、未登録の ID もそのまま届く。ここで拒否する（黙って air として書くとデータが消える）
                if (id >= registry.Count) throw new ArgumentOutOfRangeException(nameof(chunk), $"未登録のブロック ID です: {id}");
                indexById[id] = idx;
                names.Add(registry.Get(id).Name);
            }
            indices[i++] = idx;
            // 向きを持つ形なのに向きの値が無い位置は、North の行を必ず書く（何も書かずに済ませない。#126）
            if (registry.Get(id).Shape?.HasFacing == true && !chunk.Facings.ContainsKey(i - 1))
                missingFacings.Add(new KeyValuePair<int, Facing>(i - 1, Facing.North));
        }

        // 書き込み前に動きの状態を検証する（途中まで書いたデータを残さない）
        foreach (var (index, st) in chunk.BehaviorStates)
        {
            if ((uint)index >= BlockCount) throw new ArgumentOutOfRangeException(nameof(chunk), "動きの状態の添字が範囲外です。");
            if (st.CurrentState is null) throw new ArgumentNullException(nameof(chunk), "CurrentState が null です。");
            // 読み込み側は長さ 0 の状態名を破損にするので、そのようなファイルは書かない（#445）
            if (st.CurrentState.Length == 0)
                throw new ChunkNotSavableException("状態名が空（長さ 0）の動きの状態は保存できません。");
            if (Encoding.UTF8.GetByteCount(st.CurrentState) > MaxStateNameBytes)
                throw new ChunkNotSavableException("状態名が長すぎます。");
            if (st.ReceivedSignal is < 0 or > 255)
                throw new ArgumentOutOfRangeException(nameof(chunk), "ReceivedSignal は 0..255 の範囲で指定してください。");
            // 読み込み側は負の経過 tick を破損にするので、そのようなファイルは書かない（#491）
            if (st.TicksInState < 0)
                throw new ChunkNotSavableException("TicksInState は 0 以上で指定してください。");
            if (st.SignText is null) throw new ArgumentNullException(nameof(chunk), "SignText が null です。");
            if (Encoding.UTF8.GetByteCount(st.SignText) > MaxSignTextBytes)
                throw new ChunkNotSavableException("看板の文字が長すぎます。");
        }

        // 辞書の名前は BinaryWriter.Write(string) で書くと、対になっていないサロゲートが黙って U+FFFD になる。読み込み側は厳密に読むので元に戻らない。書かずに拒否する（#443）
        foreach (var n in names)
        {
            try
            {
                if (StrictUtf8.GetByteCount(n) > MaxBlockNameBytes)
                    throw new ChunkNotSavableException("ブロック名が長すぎるため、チャンクを保存できません。");
            }
            catch (EncoderFallbackException)
            {
                throw new ChunkNotSavableException("ブロック名に対になっていないサロゲートがあるため、チャンクを保存できません。");
            }
        }

        // 向きは、形を持つブロックの分だけ書く。形が向き無しでも書く（mod を戻したときに向きが残るように。#244）。捨てた件数は警告 1 件にまとめる（黙って消さない。#142）
        var facings = missingFacings;
        int unsavedFacings = 0;
        foreach (var kv in chunk.Facings)
        {
            if ((uint)kv.Key >= BlockCount) throw new ArgumentOutOfRangeException(nameof(chunk), "向きの添字が範囲外です。");
            if (!Enum.IsDefined(kv.Value)) throw new ArgumentOutOfRangeException(nameof(chunk), "向きが範囲外です。");
            if (registry.Get(chunk.Get(kv.Key % Chunk.SizeXZ, kv.Key / (Chunk.SizeXZ * Chunk.SizeXZ), kv.Key / Chunk.SizeXZ % Chunk.SizeXZ)).Shape is not null) facings.Add(kv);
            else unsavedFacings++;
        }
        if (unsavedFacings > 0)
            warnings?.Add($"チャンク {chunk.Pos} の向きを持たないブロックにある向きを {unsavedFacings} 件捨てて保存した。");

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

            // 動きの状態。状態名は文字列で書き、数値IDは保存しない
            w.Write(chunk.BehaviorStates.Count);
            foreach (var (index, st) in chunk.BehaviorStates)
            {
                w.Write(index);
                WriteStateName(w, st.CurrentState);
                w.Write(st.TicksInState);
                // 保留の操作は保存しない（操作者を保存しないため。読み込みでも捨てる。#441）。欄は常に 0 を書く
                w.Write((byte)0);
                w.Write((byte)st.ReceivedSignal);
                // 看板の文字（v4）。空でも長さ 0 で必ず書く
                WriteStateName(w, st.SignText);
            }

            // 向き（バージョン 3）
            w.Write(facings.Count);
            foreach (var (index, facing) in facings)
            {
                w.Write(index);
                w.Write((byte)facing);
            }
        }
        return ms.ToArray();
    }

    // 状態名の書き込み。長さ（7 ビット整数）＋バイト列で、BinaryWriter.Write(string) と同じ形式。
    // 孤立サロゲートは UTF-8 で表せないので、符号化で 3 バイト（ED A0..BF xx）に書き、黙って U+FFFD に変えない。
    private static void WriteStateName(BinaryWriter w, string name)
    {
        var bytes = EncodeStateName(name);
        uint x = (uint)bytes.Length;
        while (x >= 0x80) { w.Write((byte)(x | 0x80)); x >>= 7; }
        w.Write((byte)x);
        w.Write(bytes);
    }

    // 孤立サロゲートを含まない名前は Encoding.UTF8 と同じバイト列になる（既存の保存データと互換）。
    private static byte[] EncodeStateName(string name)
    {
        var list = new List<byte>(name.Length);
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (char.IsHighSurrogate(c) && i + 1 < name.Length && char.IsLowSurrogate(name[i + 1]))
            {
                list.AddRange(Encoding.UTF8.GetBytes(name.Substring(i, 2)));
                i++;
            }
            else if (char.IsSurrogate(c))
            {
                list.Add((byte)(0xE0 | (c >> 12)));
                list.Add((byte)(0x80 | ((c >> 6) & 0x3F)));
                list.Add((byte)(0x80 | (c & 0x3F)));
            }
            else
            {
                list.AddRange(Encoding.UTF8.GetBytes(c.ToString()));
            }
        }
        return list.ToArray();
    }

    // EncodeStateName の逆。ED A0..BF xx は孤立サロゲートとして読み、それ以外は UTF-8 として読む。不正な UTF-8 は例外（破損）。
    private static string DecodeStateName(byte[] b)
    {
        var sb = new StringBuilder(b.Length);
        int runStart = 0;
        int i = 0;
        while (i < b.Length)
        {
            if (b[i] == 0xED && i + 2 < b.Length && b[i + 1] is >= 0xA0 and <= 0xBF && (b[i + 2] & 0xC0) == 0x80)
            {
                sb.Append(StrictUtf8.GetString(b, runStart, i - runStart));
                sb.Append((char)((0xD << 12) | ((b[i + 1] & 0x3F) << 6) | (b[i + 2] & 0x3F)));
                i += 3;
                runStart = i;
            }
            else
            {
                i++;
            }
        }
        sb.Append(StrictUtf8.GetString(b, runStart, b.Length - runStart));
        return sb.ToString();
    }

    /// <summary>壊れていて読めない場合は Corrupt = true を返す。壊れたファイル以外が原因の例外は外へ投げる。</summary>
    public LoadResult Deserialize(byte[] data, ChunkPos expected, BlockRegistry registry)
    {
        try
        {
            using var ms = new MemoryStream(data);
            using var r = new BinaryReader(ms, Encoding.UTF8, leaveOpen: true);

            if (!r.ReadBytes(Magic.Length).AsSpan().SequenceEqual(Magic)) return Corrupt();
            var version = r.ReadByte();
            if (version is < 1 or > 4) return Corrupt();
            var pos = new ChunkPos(r.ReadInt32(), r.ReadInt32());
            if (pos != expected) return Corrupt();

            int count = r.ReadInt32();
            if (count < 0 || count > ushort.MaxValue + 1) return Corrupt();

            // 辞書インデックス → 現在のID。未知の名前は Air にして警告を1回だけ出す
            // 同じ名前の警告は 1 件にまとめる（ブロック名ごとに 1 回）
            var warnings = new List<string>();
            var warnedNames = new HashSet<string>();
            var idByIndex = new ushort[count];
            // 未登録の辞書の名前（登録済みは null）。警告はセルが使っている名前にだけ出す
            var unknownByIndex = new string?[count];
            for (int k = 0; k < count; k++)
            {
                // ReadString は不正な UTF-8 を U+FFFD に置き換える（末尾の欠けは捨てる）ので使わない（#443）
                int length = r.Read7BitEncodedInt();
                if (length < 0 || length > MaxBlockNameBytes || length > ms.Length - ms.Position) return Corrupt();
                var name = StrictUtf8.GetString(r.ReadBytes(length));
                if (registry.TryIdOf(name, out var id)) idByIndex[k] = id;
                else
                {
                    idByIndex[k] = 0;
                    unknownByIndex[k] = name;
                }
            }

            var chunk = new Chunk(pos);
            using var inflate = new GZipStream(ms, CompressionMode.Decompress, leaveOpen: true);
            using var gz = new Crc32Stream(inflate);
            var raw = new byte[BlockCount * 2];
            gz.ReadExactly(raw);
            // 未登録の名前で空気になったセル（添字 = 座標の並びと同じ）
            var unknownCell = new bool[BlockCount];
            int i = 0;
            for (int y = 0; y < Chunk.Height; y++)
            for (int z = 0; z < Chunk.SizeXZ; z++)
            for (int x = 0; x < Chunk.SizeXZ; x++, i += 2)
            {
                int idx = raw[i] | (raw[i + 1] << 8);
                if (idx >= count) return Corrupt();
                chunk.Set(x, y, z, idByIndex[idx]);
                if (unknownByIndex[idx] is { } unknownName)
                {
                    unknownCell[(y * Chunk.SizeXZ + z) * Chunk.SizeXZ + x] = true;
                    chunk.UnknownNames[(y * Chunk.SizeXZ + z) * Chunk.SizeXZ + x] = unknownName;
                    if (warnedNames.Add(unknownName))
                        warnings.Add($"チャンク {pos} の未登録のブロック名を Air として読み込みました: {unknownName}");
                }
            }

            // バージョン 2 以降のみ動きの状態の節がある（バージョン 1 には無い）
            if (version >= 2)
            {
                using var gr = new BinaryReader(gz, Encoding.UTF8, leaveOpen: true);
                int stateCount = gr.ReadInt32();
                if (stateCount < 0 || stateCount > BlockCount) return Corrupt();
                int droppedUnknownStates = 0;
                // 未登録のセルで捨てた状態の添字（重複判定に含める。捨てたものも重複は破損）
                var droppedUnknownStateIndices = new HashSet<int>();
                for (int k = 0; k < stateCount; k++)
                {
                    int index = gr.ReadInt32();
                    if ((uint)index >= BlockCount) return Corrupt();
                    // 長さを先に検証してから読む（巨大な長さによる確保を防ぐ）
                    int nameLen = gr.Read7BitEncodedInt();
                    if (nameLen <= 0 || nameLen > MaxStateNameBytes) return Corrupt();
                    var nameBytes = new byte[nameLen];
                    gr.BaseStream.ReadExactly(nameBytes);
                    var stateName = DecodeStateName(nameBytes);
                    int ticks = gr.ReadInt32();
                    // 負の経過 tick は破損とみなす（保存側は負の値を書かない）
                    if (ticks < 0) return Corrupt();
                    // 0 か 1 以外は破損とみなす（Issue #73 項目 3。0x02 を true 扱いして 0x01 に書き換えない）
                    byte pendingByte = gr.ReadByte();
                    if (pendingByte > 1) return Corrupt();
                    int signal = gr.ReadByte();
                    // 看板の文字（v4 以降のみ。v3 以前は空）。長さを先に検証してから読む
                    string signText = "";
                    if (version >= 4)
                    {
                        int signLen = gr.Read7BitEncodedInt();
                        if (signLen < 0 || signLen > MaxSignTextBytes) return Corrupt();
                        var signBytes = new byte[signLen];
                        gr.BaseStream.ReadExactly(signBytes);
                        signText = DecodeStateName(signBytes);
                    }
                    // 同じインデックスの重複は破損とみなす
                    if (chunk.BehaviorStates.ContainsKey(index) || droppedUnknownStateIndices.Contains(index)) return Corrupt();
                    // 未登録の名前で空気になったセルの状態は残さない（再保存でも書かない）
                    if (unknownCell[index]) { droppedUnknownStates++; droppedUnknownStateIndices.Add(index); continue; }
                    // 保存された保留の操作は読み込みで捨てる（Issue #441）。操作者は保存しないため、
                    // 操作者のいない保留は残すと次の Tick で意味のない遷移を起こす。0/1 の検査（上）は残す。
                    chunk.BehaviorStates[index] = new BlockBehaviorState(stateName, ticks, false, signal, signText);
                }
                if (droppedUnknownStates > 0)
                    warnings.Add($"チャンク {pos} の未登録のブロックの位置にある動きの状態を {droppedUnknownStates} 件捨てて読み込みました。");

                // バージョン 3 のみ向きの節がある
                if (version >= 3)
                {
                    int facingCount = gr.ReadInt32();
                    if (facingCount < 0 || facingCount > BlockCount) return Corrupt();
                    // 形を持たない位置の向きは捨てる（データは変えない）。形があれば向き無しでも残す（#244）。捨てた件数は警告 1 件にまとめる。
                    int droppedFacings = 0;
                    int droppedUnknownFacings = 0;
                    var seenFacingIndices = new HashSet<int>();
                    for (int k = 0; k < facingCount; k++)
                    {
                        int index = gr.ReadInt32();
                        if ((uint)index >= BlockCount) return Corrupt();
                        byte f = gr.ReadByte();
                        if (f > (byte)Facing.West) return Corrupt();
                        // 重複は、捨てる行でも破損とみなす
                        if (!seenFacingIndices.Add(index)) return Corrupt();
                        // 未登録の名前で空気になったセルの向きは、向きを持たない形とは別の理由で捨てる
                        if (unknownCell[index]) { droppedUnknownFacings++; continue; }
                        int fx = index % Chunk.SizeXZ;
                        int fz = index / Chunk.SizeXZ % Chunk.SizeXZ;
                        int fy = index / (Chunk.SizeXZ * Chunk.SizeXZ);
                        if (registry.Get(chunk.Get(fx, fy, fz)).Shape is null)
                        {
                            droppedFacings++;
                            continue;
                        }
                        chunk.Facings[index] = (Facing)f;
                    }
                    if (droppedFacings > 0)
                        warnings.Add($"チャンク {pos} の向きを持たないブロックにある向きを {droppedFacings} 件捨てて読み込みました。");
                    if (droppedUnknownFacings > 0)
                        warnings.Add($"チャンク {pos} の未登録のブロックの位置にある向きを {droppedUnknownFacings} 件捨てて読み込みました。");
                }
            }

            // 余計なデータが続く場合も破損とみなす
            if (gz.ReadByte() != -1) return Corrupt();
            // GZipStream は gzip の後ろのバイトを黙って読み捨て、位置からも分からないので、
            // gzip の終端（展開内容の CRC32 と長さ）がデータの最後に無ければ破損とみなす
            if (!gz.EndsWithTrailer(data)) return Corrupt();

            // 向きを持つ形のブロックに向きの行が無い場合（v1/v2、形が後から付いたブロック）は North にする。
            // チャンク全体を破損にしない。警告は出さない（読むたびに出ないように）。値は Facings に持たせ、次の保存で行を書く。
            for (int qi = 0; qi < BlockCount; qi++)
            {
                if (chunk.Facings.ContainsKey(qi)) continue;
                int qx = qi % Chunk.SizeXZ;
                int qz = qi / Chunk.SizeXZ % Chunk.SizeXZ;
                int qy = qi / (Chunk.SizeXZ * Chunk.SizeXZ);
                if (registry.Get(chunk.Get(qx, qy, qz)).Shape?.HasFacing != true) continue;
                chunk.Facings[qi] = Facing.North;
            }

            // 読み込み直後は保存済みの状態。再メッシュは必要
            chunk.SaveDirty = false;
            return new LoadResult(chunk, warnings, false);
        }
        // 壊れたファイルが起こす例外だけを破損にする。それ以外（プログラムの誤り、メモリ不足）は外へ投げる（#264）
        catch (Exception e) when (e is IOException or InvalidDataException or FormatException or DecoderFallbackException)
        {
            return Corrupt();
        }
    }

    private static LoadResult Corrupt() => new(null, Array.Empty<string>(), true);

    // 読んだバイトの CRC32 と長さを数える読み取り専用の中継
    private sealed class Crc32Stream(Stream inner) : Stream
    {
        private static readonly uint[] Table = Enumerable.Range(0, 256).Select(n =>
        {
            uint c = (uint)n;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            return c;
        }).ToArray();

        private uint _crc = uint.MaxValue;
        private uint _length;

        public override int Read(byte[] buffer, int offset, int count)
        {
            int n = inner.Read(buffer, offset, count);
            for (int i = offset; i < offset + n; i++) _crc = Table[(byte)(_crc ^ buffer[i])] ^ (_crc >> 8);
            _length += (uint)n;
            return n;
        }

        // 終端が無いもの（末尾の切れ、Issue #412）も false
        public bool EndsWithTrailer(ReadOnlySpan<byte> data)
        {
            Span<byte> trailer = stackalloc byte[8];
            BinaryPrimitives.WriteUInt32LittleEndian(trailer, ~_crc);
            BinaryPrimitives.WriteUInt32LittleEndian(trailer[4..], _length);
            int at = data.IndexOf(trailer);
            return at >= 0 && at + trailer.Length == data.Length;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
