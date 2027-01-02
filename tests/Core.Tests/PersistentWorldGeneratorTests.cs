using SandBox.Core;
using Xunit;

namespace Core.Tests;

public class PersistentWorldGeneratorTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sbpwg_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    // フォールバック: 全ブロックが dirt の目印チャンクを返す
    private sealed class MarkerGenerator : IWorldGenerator
    {
        private readonly ushort _id;
        public int Calls;
        public MarkerGenerator(ushort id) => _id = id;
        public Chunk Generate(ChunkPos pos, long seed)
        {
            Calls++;
            var c = new Chunk(pos);
            c.Set(0, 0, 0, _id);
            return c;
        }
    }

    [Fact]
    public void SavedChunk_IsReturnedInsteadOfFallback()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var dirt = reg.Register(new BlockDefinition("base:dirt", true, default));
        var save = new WorldSaveService(_dir);
        var saved = new Chunk(new ChunkPos(2, 3));
        saved.Set(5, 10, 5, stone);
        save.SaveChunk(saved, reg);

        var fallback = new MarkerGenerator(dirt);
        var gen = new PersistentWorldGenerator(save, reg, fallback);
        var result = gen.Generate(new ChunkPos(2, 3), 1);

        Assert.Equal(stone, result.Get(5, 10, 5));
        Assert.Equal((ushort)0, result.Get(0, 0, 0));
        Assert.Equal(0, fallback.Calls);
        Assert.False(result.SaveDirty);
    }

    [Fact]
    public void MissingFile_UsesFallback()
    {
        var reg = new BlockRegistry();
        var dirt = reg.Register(new BlockDefinition("base:dirt", true, default));
        var fallback = new MarkerGenerator(dirt);
        var gen = new PersistentWorldGenerator(new WorldSaveService(_dir), reg, fallback);

        var result = gen.Generate(new ChunkPos(0, 0), 1);

        Assert.Equal(dirt, result.Get(0, 0, 0));
        Assert.Equal(1, fallback.Calls);
        // R37: フォールバック生成のチャンクは保存対象にしない
        Assert.False(result.SaveDirty);
        Assert.Empty(gen.Warnings);
    }

    [Fact]
    public void CorruptFile_UsesFallback_RecordsWarning_KeepsFile()
    {
        var reg = new BlockRegistry();
        var dirt = reg.Register(new BlockDefinition("base:dirt", true, default));
        var save = new WorldSaveService(_dir);
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "chunk_1_1.sbch");
        var original = new byte[] { 1, 2, 3, 4, 5 };
        File.WriteAllBytes(path, original);

        var fallback = new MarkerGenerator(dirt);
        var gen = new PersistentWorldGenerator(save, reg, fallback);
        var result = gen.Generate(new ChunkPos(1, 1), 1);

        Assert.Equal(dirt, result.Get(0, 0, 0));
        Assert.Equal(1, fallback.Calls);
        Assert.False(result.SaveDirty);
        Assert.NotEmpty(gen.Warnings);
        Assert.True(File.Exists(path));
        Assert.Equal(original, File.ReadAllBytes(path));
    }

    [Fact]
    public void CorruptFile_IsBackedUpBeforeFirstSave_OriginalBytesKept()
    {
        var reg = new BlockRegistry();
        var dirt = reg.Register(new BlockDefinition("base:dirt", true, default));
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var save = new WorldSaveService(_dir);
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "chunk_1_1.sbch");
        var original = new byte[] { 9, 8, 7, 6, 5, 4, 3 };
        File.WriteAllBytes(path, original);

        var gen = new PersistentWorldGenerator(save, reg, new MarkerGenerator(dirt));
        var chunk = gen.Generate(new ChunkPos(1, 1), 1);
        chunk.Set(4, 4, 4, stone);
        save.SaveChunk(chunk, reg);

        // 退避先: chunk_1_1.sbch.corrupt-yyyyMMddHHmmss（world.json と同じ規則）
        var backups = Directory.GetFiles(_dir, "chunk_1_1.sbch.corrupt-*");
        Assert.Single(backups);
        Assert.Equal(original, File.ReadAllBytes(backups[0]));
        // 保存後の本体は新しい内容で、読み直すと編集したブロックが残る
        var reloaded = new PersistentWorldGenerator(save, reg, new MarkerGenerator(dirt)).Generate(new ChunkPos(1, 1), 1);
        Assert.Equal(stone, reloaded.Get(4, 4, 4));
        Assert.Empty(new PersistentWorldGenerator(save, reg, new MarkerGenerator(dirt)).Warnings);
    }

    [Fact]
    public void HealthyChunk_Save_DoesNotBackUp_AndKeepsOriginalBytes()
    {
        var reg = new BlockRegistry();
        var dirt = reg.Register(new BlockDefinition("base:dirt", true, default));
        var save = new WorldSaveService(_dir);
        var first = new Chunk(new ChunkPos(1, 1));
        first.Set(1, 1, 1, dirt);
        save.SaveChunk(first, reg);
        var path = Path.Combine(_dir, "chunk_1_1.sbch");
        var before = File.ReadAllBytes(path);

        var loaded = save.LoadChunk(new ChunkPos(1, 1), reg);
        Assert.False(loaded.Corrupt);
        // 再保存（同じ内容）でも退避は走らず、ファイルは同じバイト列のまま
        save.SaveChunk(loaded.Chunk!, reg);

        Assert.Empty(Directory.GetFiles(_dir, "*.corrupt-*"));
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    [Fact]
    public void CorruptChunk_SavedTwice_IsBackedUpOnlyOnce()
    {
        var reg = new BlockRegistry();
        var dirt = reg.Register(new BlockDefinition("base:dirt", true, default));
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var save = new WorldSaveService(_dir);
        Directory.CreateDirectory(_dir);
        File.WriteAllBytes(Path.Combine(_dir, "chunk_1_1.sbch"), new byte[] { 9, 8, 7, 6, 5, 4, 3 });

        var chunk = new PersistentWorldGenerator(save, reg, new MarkerGenerator(dirt)).Generate(new ChunkPos(1, 1), 1);
        chunk.Set(4, 4, 4, stone);
        save.SaveChunk(chunk, reg);
        chunk.Set(5, 5, 5, stone);
        save.SaveChunk(chunk, reg);

        Assert.Single(Directory.GetFiles(_dir, "chunk_1_1.sbch.corrupt-*"));
    }

    [Fact]
    public void CorruptChunk_WhoseFileVanished_DoesNotBackUpHealthyFileLater()
    {
        var reg = new BlockRegistry();
        var dirt = reg.Register(new BlockDefinition("base:dirt", true, default));
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var save = new WorldSaveService(_dir);
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "chunk_1_1.sbch");
        File.WriteAllBytes(path, new byte[] { 9, 8, 7, 6, 5, 4, 3 });
        var chunk = new PersistentWorldGenerator(save, reg, new MarkerGenerator(dirt)).Generate(new ChunkPos(1, 1), 1);
        File.Delete(path); // 破損ファイルが消えた状態で最初の保存（退避するものが無い）
        save.SaveChunk(chunk, reg);
        Assert.Empty(Directory.GetFiles(_dir, "*.corrupt-*"));

        chunk.Set(4, 4, 4, stone);
        save.SaveChunk(chunk, reg); // 健全なファイルを退避してはいけない

        Assert.Empty(Directory.GetFiles(_dir, "*.corrupt-*"));
    }

    [Fact]
    public void TransientIoError_OnLoad_IsNotTreatedAsCorrupt_AndHealthyFileIsKept()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var save = new WorldSaveService(_dir);
        var healthy = new Chunk(new ChunkPos(1, 1));
        healthy.Set(4, 4, 4, stone);
        save.SaveChunk(healthy, reg);
        var path = Path.Combine(_dir, "chunk_1_1.sbch");
        var before = File.ReadAllBytes(path);

        // ファイルを開く時点で IOException（ロック中などの一時的な失敗を模擬。ファイルの中身は壊れていない）
        var failing = new WorldSaveService(_dir, null, p => throw new IOException("injected open failure: " + p));
        Assert.Throws<IOException>(() => failing.LoadChunk(new ChunkPos(1, 1), reg));

        // 破損扱いにしないので退避は作られず、健全なファイルもそのまま残る
        Assert.Empty(Directory.GetFiles(_dir, "*.corrupt-*"));
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    [Fact]
    public void TransientIoError_OnLoad_Generate_DoesNotThrow_AddsOneWarning_AndReturnsNotDirty()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var dirt = reg.Register(new BlockDefinition("base:dirt", true, default));
        var healthy = new Chunk(new ChunkPos(1, 1));
        healthy.Set(4, 4, 4, stone);
        new WorldSaveService(_dir).SaveChunk(healthy, reg);
        var path = Path.Combine(_dir, "chunk_1_1.sbch");
        var before = File.ReadAllBytes(path);

        // 読み込みで IOException（一時的なロックなどを模擬）。Generate はこれで止まらず、フォールバックで返す
        var failing = new WorldSaveService(_dir, null, p => throw new IOException("injected open failure: " + p));
        var fallback = new MarkerGenerator(dirt);
        var gen = new PersistentWorldGenerator(failing, reg, fallback);

        var result = gen.Generate(new ChunkPos(1, 1), 1);

        Assert.Equal(dirt, result.Get(0, 0, 0));
        Assert.Equal(1, fallback.Calls);
        Assert.False(result.SaveDirty);
        Assert.Single(gen.Warnings);
        // 健全なファイルは退避も上書きもされない
        Assert.Empty(Directory.GetFiles(_dir, "*.corrupt-*"));
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    [Fact]
    public void TransientIoError_OnLoad_ThenSave_ThrowsAndKeepsOriginalBytes()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var dirt = reg.Register(new BlockDefinition("base:dirt", true, default));
        var healthy = new Chunk(new ChunkPos(1, 1));
        healthy.Set(4, 4, 4, stone);
        new WorldSaveService(_dir).SaveChunk(healthy, reg);
        var path = Path.Combine(_dir, "chunk_1_1.sbch");
        var before = File.ReadAllBytes(path);

        // 読み込みだけ IOException（一時的なロックを模擬）。Generate はフォールバックで返す
        var failing = new WorldSaveService(_dir, null, p => throw new IOException("injected open failure: " + p));
        var chunk = new PersistentWorldGenerator(failing, reg, new MarkerGenerator(dirt)).Generate(new ChunkPos(1, 1), 1);
        chunk.Set(5, 5, 5, stone);

        // 読めなかったチャンクは上書きしない。書込は IOException で止まり、元のファイルは変わらない
        Assert.Throws<IOException>(() => failing.SaveChunk(chunk, reg));
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Empty(Directory.GetFiles(_dir, "*.corrupt-*"));
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp"));
    }

    [Fact]
    public void TransientIoError_OnLoad_ThenFileReadable_SaveRereadsAndAbortsKeepingHealthyFile()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var dirt = reg.Register(new BlockDefinition("base:dirt", true, default));
        var healthy = new Chunk(new ChunkPos(1, 1));
        healthy.Set(4, 4, 4, stone);
        new WorldSaveService(_dir).SaveChunk(healthy, reg);
        var path = Path.Combine(_dir, "chunk_1_1.sbch");
        var before = File.ReadAllBytes(path);

        // 最初の読み込みだけ失敗し、保存の時点では読めるようになっている
        int calls = 0;
        var flaky = new WorldSaveService(_dir, null, p =>
        {
            if (calls++ == 0) throw new IOException("injected transient failure");
            return File.ReadAllBytes(p);
        });
        var chunk = new PersistentWorldGenerator(flaky, reg, new MarkerGenerator(dirt)).Generate(new ChunkPos(1, 1), 1);
        chunk.Set(5, 5, 5, stone);

        // 保存は読み直してから行う。読めた時点で健全なファイルなので、上書きも退避もせず保存を中止する（#330）
        Assert.Throws<IOException>(() => flaky.SaveChunk(chunk, reg));
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Empty(Directory.GetFiles(_dir, "*.corrupt-*"));
        var reloaded = new WorldSaveService(_dir).LoadChunk(new ChunkPos(1, 1), reg);
        Assert.False(reloaded.Corrupt);
        // 元の 4,4,4 の石は本体に残る（仮生成の編集 5,5,5 は保存されない）
        Assert.Equal(stone, reloaded.Chunk!.Get(4, 4, 4));
        Assert.Equal(0, reloaded.Chunk!.Get(5, 5, 5));
    }

    [Fact]
    public void TransientIoError_OnLoad_ThenSuccessfulLoad_AllowsSaveAgain()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var dirt = reg.Register(new BlockDefinition("base:dirt", true, default));
        var healthy = new Chunk(new ChunkPos(1, 1));
        healthy.Set(4, 4, 4, stone);
        new WorldSaveService(_dir).SaveChunk(healthy, reg);
        var path = Path.Combine(_dir, "chunk_1_1.sbch");
        var before = File.ReadAllBytes(path);

        // 最初の読み込みだけ失敗し、2回目以降は成功する
        int calls = 0;
        var flaky = new WorldSaveService(_dir, null, p =>
        {
            if (calls++ == 0) throw new IOException("injected transient failure");
            return File.ReadAllBytes(p);
        });
        new PersistentWorldGenerator(flaky, reg, new MarkerGenerator(dirt)).Generate(new ChunkPos(1, 1), 1);

        // 読めた後は記録が外れ、編集した内容を通常どおり保存できる
        var loaded = flaky.LoadChunk(new ChunkPos(1, 1), reg);
        Assert.False(loaded.Corrupt);
        loaded.Chunk!.Set(5, 5, 5, dirt);
        flaky.SaveChunk(loaded.Chunk!, reg);

        Assert.NotEqual(before, File.ReadAllBytes(path));
        var reloaded = new WorldSaveService(_dir).LoadChunk(new ChunkPos(1, 1), reg);
        Assert.Equal(dirt, reloaded.Chunk!.Get(5, 5, 5));
        Assert.Equal(stone, reloaded.Chunk!.Get(4, 4, 4));
    }

    [Fact]
    public void TickScheduler_StartTick_RestoresCount()
    {
        var reg = new BlockRegistry();
        var sched = new TickScheduler(new World(reg), reg, ticksPerSecond: 20, startTick: 500);
        Assert.Equal(500, sched.TickCount);
        sched.Advance(0.05);
        Assert.Equal(501, sched.TickCount);
    }

    // #143 / #330: 読み込みの一時的な IOException で生成地形を返したチャンクを、後で編集して保存すると、
    // 健全な元ファイル（保存済みの編集）が退避されて生成地形で上書きされ、編集が消えていた。
    // 健全なファイルは上書きも退避もせず、保存を中止すること。
    [Fact]
    public void TransientReadFailure_ThenHealthyFile_SaveDoesNotOverwriteOrBackUpHealthyFile()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sb143_" + Guid.NewGuid().ToString("N"));
        try
        {
            var reg = new BlockRegistry();
            var stone = reg.Register(new BlockDefinition("base:stone", true, default));
            var dirt = reg.Register(new BlockDefinition("base:dirt", true, default));
            var pos = new ChunkPos(1, 1);
            var path = Path.Combine(dir, "chunk_1_1.sbch");

            // 保存済みの編集（stone）が入った健全なファイル
            var saved = new Chunk(pos);
            saved.Set(4, 4, 4, stone);
            new WorldSaveService(dir).SaveChunk(saved, reg);
            var original = File.ReadAllBytes(path);

            // 最初の読み込みだけ、ロックされていて読めない
            var locked = true;
            byte[] ReadFile(string p)
            {
                if (locked) throw new IOException("locked");
                return File.ReadAllBytes(p);
            }
            var save = new WorldSaveService(dir, null, ReadFile);
            var gen = new PersistentWorldGenerator(save, reg, new MarkerGenerator(dirt));
            var chunk = gen.Generate(pos, 1);
            Assert.Equal(dirt, chunk.Get(0, 0, 0)); // 読めなかったので生成地形

            // ロックが外れてから、そのチャンクを編集して保存する
            locked = false;
            chunk.Set(0, 0, 0, stone);
            var ex = Record.Exception(() => save.SaveChunk(chunk, reg));

            // 健全なファイルは上書きせず、退避も作らず、保存を中止する
            Assert.IsType<IOException>(ex);
            Assert.Equal(original, File.ReadAllBytes(path));
            Assert.Empty(Directory.GetFiles(dir, "*.corrupt-*"));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void UnreadableChunk_EditIsRefused_AndFileIsNeverWritten()
    {
        var reg = new BlockRegistry();
        var stone = reg.Register(new BlockDefinition("base:stone", true, default));
        var dirt = reg.Register(new BlockDefinition("base:dirt", true, default));
        var pos = new ChunkPos(1, 1);
        var path = Path.Combine(_dir, "chunk_1_1.sbch");
        // 読めた場合は「破損」と判定される内容。読み込みに失敗したファイルは、後でどう見えても触らない
        Directory.CreateDirectory(_dir);
        var original = new byte[] { 1, 2, 3 };
        File.WriteAllBytes(path, original);

        int calls = 0;
        var save = new WorldSaveService(_dir, null, p =>
        {
            if (calls++ == 0) throw new IOException("injected transient failure");
            return File.ReadAllBytes(p);
        });
        var world = new World(reg);
        world.AddChunk(new PersistentWorldGenerator(save, reg, new MarkerGenerator(dirt)).Generate(pos, 1));
        var target = new WorldPos(16, 10, 16);

        Assert.False(SinglePlacement.CanPlace(world, target));
        var fill = FillOperation.Fill(world, target, target, FillMode.Replace, stone);
        Assert.Equal(0, fill.ChangedCount);
        world.SetBlock(target, stone);

        Assert.Equal(0, world.GetBlock(target));
        Assert.False(world.GetChunk(pos)!.SaveDirty);
        Assert.Empty(new ChunkManager(world, new MarkerGenerator(dirt), 1).SaveDirtyChunks(save, reg));
        var ex = Assert.Throws<IOException>(() => save.SaveChunk(world.GetChunk(pos)!, reg));
        Assert.Contains("読み取り専用", ex.Message);
        Assert.Equal(original, File.ReadAllBytes(path));
        Assert.Empty(Directory.GetFiles(_dir, "*.corrupt-*"));
    }
}
