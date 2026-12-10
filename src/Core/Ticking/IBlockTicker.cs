namespace SandBox.Core;

/// <summary>ティックごとに自分の状態を更新するブロックの処理。</summary>
public interface IBlockTicker
{
    void Tick(World world, WorldPos pos, ushort id);
}
