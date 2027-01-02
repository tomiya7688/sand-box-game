using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class StorageTests
{
    [Fact]
    public void RoundTrip_PreservesBlocks()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var chunk = new Chunk(new ChunkPos(1, -1));
        chunk.Set(3, 20, 7, stone);

        var ser = new ChunkSerializer();
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(1, -1), reg);
        Assert.False(result.Corrupt);
        Assert.Equal(stone, result.Chunk!.Get(3, 20, 7));
    }

    [Fact]
    public void TruncatedFile_IsReportedAsCorrupt_NotThrown()
    {
        var reg = new BlockRegistry();
        var ser = new ChunkSerializer();
        var bytes = ser.Serialize(new Chunk(new ChunkPos(0, 0)), reg);
        var result = ser.Deserialize(bytes[..10], new ChunkPos(0, 0), reg);
        Assert.True(result.Corrupt);
        Assert.Null(result.Chunk);
    }

    [Fact]
    public void UnknownBlockName_LoadsAsAirWithWarning()
    {
        // 保存時は "mod:gone" を使い、読み込み時の登録には含めない
        var saveReg = new BlockRegistry();
        var gone = saveReg.Register(new BlockDefinition("mod:gone", true, default));
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(0, 0, 0, gone);
        var ser = new ChunkSerializer();
        var bytes = ser.Serialize(chunk, saveReg);

        var loadReg = new BlockRegistry();
        var result = ser.Deserialize(bytes, new ChunkPos(0, 0), loadReg);
        Assert.False(result.Corrupt);
        Assert.Equal((ushort)0, result.Chunk!.Get(0, 0, 0));
        Assert.Single(result.Warnings);
    }

    [Fact]
    public void UnknownBlockName_WarningContainsNameAndChunkPos()
    {
        var saveReg = new BlockRegistry();
        var gone = saveReg.Register(new BlockDefinition("mod:gone", true, default));
        var pos = new ChunkPos(4, -7);
        var chunk = new Chunk(pos);
        chunk.Set(0, 0, 0, gone);
        var ser = new ChunkSerializer();
        var bytes = ser.Serialize(chunk, saveReg);

        var result = ser.Deserialize(bytes, pos, new BlockRegistry());
        var warning = Assert.Single(result.Warnings);
        Assert.Contains("mod:gone", warning);
        Assert.Contains(pos.ToString(), warning);
    }

    [Fact]
    public void UnknownBlockName_SameNameTwiceInFile_WarnsOnlyOnce()
    {
        // 同じ名前が辞書に 2 回入ったファイルを作る（登録は重複できないので、
        // 別名の 2 件を保存してから、ヘッダの名前バイト列を同じ長さの同名に書き換える）
        var saveReg = new BlockRegistry();
        var first = saveReg.Register(new BlockDefinition("mod:aaaa", true, default));
        var second = saveReg.Register(new BlockDefinition("mod:bbbb", true, default));
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.Set(0, 0, 0, first);
        chunk.Set(1, 0, 0, second);
        var ser = new ChunkSerializer();
        var bytes = ser.Serialize(chunk, saveReg);

        var from = System.Text.Encoding.UTF8.GetBytes("mod:bbbb");
        var to = System.Text.Encoding.UTF8.GetBytes("mod:aaaa");
        int at = -1;
        for (int i = 0; i + from.Length <= bytes.Length && at < 0; i++)
            if (bytes.AsSpan(i, from.Length).SequenceEqual(from)) at = i;
        Assert.True(at >= 0);
        to.CopyTo(bytes, at);

        var loadReg = new BlockRegistry();
        var result = ser.Deserialize(bytes, new ChunkPos(0, 0), loadReg);
        Assert.False(result.Corrupt);
        Assert.Equal((ushort)0, result.Chunk!.Get(0, 0, 0));
        Assert.Equal((ushort)0, result.Chunk!.Get(1, 0, 0));
        Assert.Single(result.Warnings);
    }

    [Fact]
    public void SaveChunk_FailureMidWrite_KeepsPreviousFile()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sbtest-" + Guid.NewGuid().ToString("N"));
        try
        {
            var reg = new BlockRegistry();
            var stone = reg.Register(new BlockDefinition("base:stone", true, default));
            var pos = new ChunkPos(2, 3);
            var chunk = new Chunk(pos);
            chunk.Set(1, 1, 1, stone);

            // 1 回目は正常に保存する
            new WorldSaveService(dir).SaveChunk(chunk, reg);
            var path = Directory.GetFiles(dir).Single();
            var before = File.ReadAllBytes(path);

            // 2 回目は内容を変え、一時ファイルへの書込途中で失敗させる
            chunk.Set(5, 5, 5, stone);
            var failing = new WorldSaveService(dir, _ => throw new IOException("injected"));
            Assert.Throws<IOException>(() => failing.SaveChunk(chunk, reg));

            Assert.Equal(before, File.ReadAllBytes(path));
            Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    // 破損チャンクを退避して上書きしたとき、警告に退避先のパスを含める（利用者が元のバイト列を探せるように）。
    [Fact]
    public void SaveChunk_CorruptFile_WarningNamesBackupPath()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sbwarn_" + Guid.NewGuid().ToString("N"));
        try
        {
            var reg = new BlockRegistry();
            var stone = reg.Register(new BlockDefinition("base:stone", true, default));
            var pos = new ChunkPos(5, 6);
            Directory.CreateDirectory(dir);
            var canonical = Path.Combine(dir, "chunk_5_6.sbch");
            File.WriteAllBytes(canonical, new byte[] { 0x0A, 0x0B, 0x0C });

            var now = new DateTime(2026, 5, 6, 7, 8, 9);
            var save = new WorldSaveService(dir, null, File.ReadAllBytes, () => now);
            Assert.True(save.LoadChunk(pos, reg).Corrupt);

            var chunk = new Chunk(pos);
            chunk.Set(1, 1, 1, stone);
            chunk.SaveDirty = true;
            var warnings = save.SaveChunk(chunk, reg);

            var backup = Assert.Single(Directory.GetFiles(dir, "chunk_5_6.sbch.corrupt-*"));
            var warning = Assert.Single(warnings);
            Assert.Contains(backup, warning);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void SaveChunk_CorruptFile_BackupWriteFails_KeepsCanonicalFileUntouched()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sbbackup_" + Guid.NewGuid().ToString("N"));
        try
        {
            var reg = new BlockRegistry();
            var stone = reg.Register(new BlockDefinition("base:stone", true, default));
            var pos = new ChunkPos(3, 4);
            Directory.CreateDirectory(dir);
            var canonical = Path.Combine(dir, "chunk_3_4.sbch");
            var corruptBytes = new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05 };
            File.WriteAllBytes(canonical, corruptBytes);

            var now = new DateTime(2026, 1, 2, 3, 4, 5);
            var save = new WorldSaveService(dir, null, File.ReadAllBytes, () => now);

            // 破損として読み、保存時に退避対象として記録させる
            Assert.True(save.LoadChunk(pos, reg).Corrupt);

            // 退避名を書けない状態にする（同じ名前をディレクトリで塞ぐ）
            var backupName = canonical + ".corrupt-" + now.ToString("yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture);
            Directory.CreateDirectory(backupName);

            var chunk = new Chunk(pos);
            chunk.Set(1, 1, 1, stone);
            chunk.SaveDirty = true;
            Assert.Throws<IOException>(() => save.SaveChunk(chunk, reg));

            // 退避の書込みが失敗したら、正式な名前のファイルは元の破損バイト列のまま、一時ファイルも残らない
            Assert.Equal(corruptBytes, File.ReadAllBytes(canonical));
            Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
            // 保存は済んでいないので、まだ保存待ちのまま
            Assert.True(chunk.SaveDirty);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void SaveChunk_WhenCanonicalPathIsDirectory_ThrowsAndKeepsDirectory()
    {
        // 退避の中身は、このテストでは確かめない（例外と正式な名前の状態だけを見る）。
        var dir = Path.Combine(Path.GetTempPath(), "sbmove_" + Guid.NewGuid().ToString("N"));
        try
        {
            var reg = new BlockRegistry();
            var stone = reg.Register(new BlockDefinition("base:stone", true, default));
            var pos = new ChunkPos(5, 6);
            Directory.CreateDirectory(dir);
            var canonical = Path.Combine(dir, "chunk_5_6.sbch");
            var originalBytes = new byte[] { 0x0A, 0x0B, 0x0C, 0x0D, 0x0E };
            File.WriteAllBytes(canonical, originalBytes);

            var now = new DateTime(2026, 2, 3, 4, 5, 6);
            var save = new WorldSaveService(dir, null, File.ReadAllBytes, () => now);

            // 前提: 破損として読めている
            Assert.True(save.LoadChunk(pos, reg).Corrupt);

            // 正式な名前のファイルを消し、同じ名前を空のディレクトリに差し替える（そこへの移動を失敗させる）
            File.Delete(canonical);
            Directory.CreateDirectory(canonical);

            var chunk = new Chunk(pos);
            chunk.Set(1, 1, 1, stone);
            chunk.SaveDirty = true;
            // Windows ではディレクトリ上への File.Move が UnauthorizedAccessException、Linux では IOException を投げる
            var ex = Record.Exception(() => save.SaveChunk(chunk, reg));
            Assert.NotNull(ex);
            Assert.True(
                ex is IOException || (OperatingSystem.IsWindows() && ex is UnauthorizedAccessException),
                $"期待した例外型ではありません: {ex!.GetType().FullName}");

            // 正式な名前は変わらずディレクトリのまま
            Assert.True(Directory.Exists(canonical));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void SaveChunk_CorruptFile_CommitMoveFails_KeepsFileAtCanonicalPath()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sbcommit_" + Guid.NewGuid().ToString("N"));
        try
        {
            var reg = new BlockRegistry();
            var stone = reg.Register(new BlockDefinition("base:stone", true, default));
            var pos = new ChunkPos(7, 8);
            Directory.CreateDirectory(dir);
            var canonical = Path.Combine(dir, "chunk_7_8.sbch");
            var corruptBytes = new byte[] { 0x11, 0x22, 0x33, 0x44, 0x55 };
            File.WriteAllBytes(canonical, corruptBytes);

            var now = new DateTime(2026, 3, 4, 5, 6, 7);
            var failNextMove = true;
            // 書込み後・移動前に一時ファイルを消し、File.Move を失敗させる（退避は成功させたうえで）
            var save = new WorldSaveService(dir, s =>
            {
                if (failNextMove)
                {
                    failNextMove = false;
                    File.Delete(((FileStream)s).Name);
                }
            }, File.ReadAllBytes, () => now);

            // 前提: 破損として読めていて、保存時に退避対象として記録されている
            Assert.True(save.LoadChunk(pos, reg).Corrupt);

            var chunk = new Chunk(pos);
            chunk.Set(1, 1, 1, stone);
            chunk.SaveDirty = true;
            Assert.ThrowsAny<IOException>(() => save.SaveChunk(chunk, reg));

            // 移動が失敗したら、正式な名前のファイルは元の破損バイト列のまま残り、一時ファイルも残らない
            Assert.True(File.Exists(canonical));
            Assert.Equal(corruptBytes, File.ReadAllBytes(canonical));
            Assert.Empty(Directory.GetFiles(dir, "*.tmp"));
            Assert.True(chunk.SaveDirty);

            // 退避先の記録は残っているので、移動が成功する再試行では元のバイト列が退避される
            save.SaveChunk(chunk, reg);
            var backups = Directory.GetFiles(dir, "chunk_7_8.sbch.corrupt-*");
            Assert.Single(backups);
            Assert.Equal(corruptBytes, File.ReadAllBytes(backups[0]));
            Assert.False(chunk.SaveDirty);
            Assert.False(save.LoadChunk(pos, reg).Corrupt);
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void BehaviorState_SurvivesRoundTrip()
    {
        var reg = new BlockRegistry();
        var ser = new ChunkSerializer();
        var chunk = new Chunk(new ChunkPos(1, 1));
        chunk.SetBehaviorState(2, 10, 2, new BlockBehaviorState("opening", 7, true, 9));
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(1, 1), reg);
        Assert.False(result.Corrupt);
        var s = result.Chunk!.GetBehaviorState(2, 10, 2)!.Value;
        Assert.Equal("opening", s.CurrentState);
        Assert.Equal(7, s.TicksInState);
        // Issue #441: 保留の操作は読み込みで消す（操作者は保存しないため）。以前は true が残っていた
        Assert.False(s.InteractPending);
        Assert.Equal(9, s.ReceivedSignal);
        Assert.False(result.Chunk.SaveDirty);
    }

    [Fact]
    public void InteractPending_IsClearedOnLoad()
    {
        // Issue #441: 操作者は保存されないため、保存された保留の操作は読み込み時に必ず消す
        var reg = new BlockRegistry();
        var ser = new ChunkSerializer();
        var chunk = new Chunk(new ChunkPos(1, 1));
        chunk.SetBehaviorState(2, 10, 2, new BlockBehaviorState("opening", 7, true, 9));
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(1, 1), reg);
        Assert.False(result.Corrupt);
        var s = result.Chunk!.GetBehaviorState(2, 10, 2)!.Value;
        Assert.False(s.InteractPending);
    }

    [Fact]
    public void InteractPendingByte0x02_IsCorrupt()
    {
        // 0 と 1 以外は破損として拒否する（Issue #73 項目 3）。true 扱いで 0x01 に書き換えない
        var reg = new BlockRegistry();
        var ser = new ChunkSerializer();
        var bytes = BuildVersion2(new ChunkPos(0, 0), w =>
        {
            w.Write(1); w.Write(0); w.Write("opening");
            w.Write(4); w.Write((byte)0x02); w.Write((byte)3);
        });
        var loaded = ser.Deserialize(bytes, new ChunkPos(0, 0), reg);
        Assert.True(loaded.Corrupt);
    }

    [Fact]
    public void Version1File_StillLoads()
    {
        // バージョン 1 形式（動きの状態なし）のバイト列を手で組み立てて読む
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var bytes = BuildVersion1(new ChunkPos(4, -2), "base:stone", 3, 20, 7);
        var result = new ChunkSerializer().Deserialize(bytes, new ChunkPos(4, -2), reg);
        Assert.False(result.Corrupt);
        Assert.Equal(stone, result.Chunk!.Get(3, 20, 7));
        Assert.Equal((ushort)0, result.Chunk.Get(0, 0, 0));
        Assert.Empty(result.Chunk.BehaviorStates);
    }

    [Fact]
    public void TruncatedVersion2File_IsReportedAsCorrupt_NotThrown()
    {
        var reg = new BlockRegistry();
        var ser = new ChunkSerializer();
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.SetBehaviorState(1, 1, 1, new BlockBehaviorState("opening", 3, false, 0));
        var bytes = ser.Serialize(chunk, reg);
        foreach (var cut in new[] { bytes.Length - 12, bytes.Length - 20, bytes.Length / 2, 40 })
        {
            var result = ser.Deserialize(bytes[..cut], new ChunkPos(0, 0), reg);
            Assert.True(result.Corrupt);
            Assert.Null(result.Chunk);
        }
    }

    [Fact]
    public void SetBehaviorState_MarksChunkSaveDirty()
    {
        var chunk = new Chunk(new ChunkPos(0, 0));
        Assert.False(chunk.SaveDirty);
        chunk.SetBehaviorState(0, 0, 0, new BlockBehaviorState("closed", 0, false, 0));
        Assert.True(chunk.SaveDirty);
    }

    [Fact]
    public void HostileNameLength_IsCorrupt()
    {
        var reg = new BlockRegistry();
        var bytes = BuildVersion2(new ChunkPos(0, 0), w =>
        {
            w.Write(1); w.Write(5);
            w.Write7BitEncodedInt(int.MaxValue);
        });
        var result = new ChunkSerializer().Deserialize(bytes, new ChunkPos(0, 0), reg);
        Assert.True(result.Corrupt);
        Assert.Null(result.Chunk);
    }

    [Fact]
    public void NameOf257Bytes_IsCorrupt_And256RoundTrips()
    {
        var reg = new BlockRegistry();
        var ser = new ChunkSerializer();
        var tooLong = BuildVersion2(new ChunkPos(0, 0), w =>
        {
            w.Write(1); w.Write(5); w.Write(new string('a', 257));
            w.Write(0); w.Write((byte)0); w.Write((byte)0);
        });
        Assert.True(ser.Deserialize(tooLong, new ChunkPos(0, 0), reg).Corrupt);

        var chunk = new Chunk(new ChunkPos(0, 0));
        var name = new string('b', 256);
        chunk.SetBehaviorState(0, 0, 0, new BlockBehaviorState(name, 1, false, 2));
        var result = ser.Deserialize(ser.Serialize(chunk, reg), new ChunkPos(0, 0), reg);
        Assert.False(result.Corrupt);
        Assert.Equal(name, result.Chunk!.GetBehaviorState(0, 0, 0)!.Value.CurrentState);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(65537)]
    public void BadStateCount_IsCorrupt(int count)
    {
        var bytes = BuildVersion2(new ChunkPos(0, 0), w => w.Write(count));
        Assert.True(new ChunkSerializer().Deserialize(bytes, new ChunkPos(0, 0), new BlockRegistry()).Corrupt);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(65536)]
    public void BadStateIndex_IsCorrupt(int index)
    {
        var bytes = BuildVersion2(new ChunkPos(0, 0), w =>
        {
            w.Write(1); w.Write(index); w.Write("x");
            w.Write(0); w.Write((byte)0); w.Write((byte)0);
        });
        Assert.True(new ChunkSerializer().Deserialize(bytes, new ChunkPos(0, 0), new BlockRegistry()).Corrupt);
    }

    [Fact]
    public void DuplicateStateIndex_IsCorrupt()
    {
        var bytes = BuildVersion2(new ChunkPos(0, 0), w =>
        {
            for (int k = 0; k < 2; k++)
            {
                if (k == 0) w.Write(2);
                w.Write(7); w.Write("x");
                w.Write(0); w.Write((byte)0); w.Write((byte)0);
            }
        });
        Assert.True(new ChunkSerializer().Deserialize(bytes, new ChunkPos(0, 0), new BlockRegistry()).Corrupt);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(256)]
    public void Serialize_RejectsSignalOutside0To255(int signal)
    {
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.SetBehaviorState(0, 0, 0, new BlockBehaviorState("x", 0, false, signal));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChunkSerializer().Serialize(chunk, new BlockRegistry()));
    }

    [Fact]
    public void Serialize_NullStateName_ThrowsArgumentNull()
    {
        var chunk = new Chunk(new ChunkPos(0, 0));
        chunk.SetBehaviorState(0, 0, 0, new BlockBehaviorState(null!, 0, false, 0));
        Assert.Throws<ArgumentNullException>(() => new ChunkSerializer().Serialize(chunk, new BlockRegistry()));
    }

    [Fact]
    public void UnknownVersionByte_IsCorrupt()
    {
        var reg = new BlockRegistry();
        var ser = new ChunkSerializer();
        var bytes = ser.Serialize(new Chunk(new ChunkPos(0, 0)), reg);
        bytes[4] = 9;
        var result = ser.Deserialize(bytes, new ChunkPos(0, 0), reg);
        Assert.True(result.Corrupt);
        Assert.Null(result.Chunk);
    }

    // バージョン 2 のバイト列を、動きの状態の節を任意に書いて組み立てる
    private static byte[] BuildVersion2(ChunkPos pos, Action<System.IO.BinaryWriter> writeStates)
    {
        using var ms = new MemoryStream();
        using (var w = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write("SBCH"u8.ToArray());
            w.Write((byte)2);
            w.Write(pos.CX);
            w.Write(pos.CZ);
            w.Write(1);
            w.Write("base:air");
        }
        using (var gz = new System.IO.Compression.GZipStream(ms, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
        using (var w = new System.IO.BinaryWriter(gz))
        {
            for (int i = 0; i < Chunk.SizeXZ * Chunk.Height * Chunk.SizeXZ; i++) w.Write((ushort)0);
            writeStates(w);
        }
        return ms.ToArray();
    }

    private static byte[] BuildVersion1(ChunkPos pos, string blockName, int x, int y, int z)
    {
        using var ms = new MemoryStream();
        using (var w = new System.IO.BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write("SBCH"u8.ToArray());
            w.Write((byte)1);
            w.Write(pos.CX);
            w.Write(pos.CZ);
            w.Write(2);
            w.Write("base:air");
            w.Write(blockName);
        }
        using (var gz = new System.IO.Compression.GZipStream(ms, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
        using (var w = new System.IO.BinaryWriter(gz))
        {
            int target = (y * Chunk.SizeXZ + z) * Chunk.SizeXZ + x;
            for (int i = 0; i < Chunk.SizeXZ * Chunk.Height * Chunk.SizeXZ; i++)
                w.Write((ushort)(i == target ? 1 : 0));
        }
        return ms.ToArray();
    }
}
