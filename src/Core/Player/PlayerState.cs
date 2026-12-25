namespace SandBox.Core;

/// <summary>
/// プレイヤーの状態（最小）。体力と位置を持ち、Respawn() で初期体力とリスポーン地点へ戻す。
/// ダメージ源、死亡判定、リスポーンの契機は未決のため、ここでは扱わない（Issue #309）。
/// </summary>
public sealed class PlayerState
{
    public const int InitialHealth = 20;
    public const int MaxHealthValue = 20;

    public PlayerState(WorldPos respawnPosition)
    {
        RespawnPosition = respawnPosition;
        Position = respawnPosition;
        Health = InitialHealth;
    }

    /// <summary>リスポーン地点。</summary>
    public WorldPos RespawnPosition { get; }

    /// <summary>現在の体力。</summary>
    public int Health { get; private set; }

    /// <summary>最大体力。</summary>
    public int MaxHealth => MaxHealthValue;

    /// <summary>体力が 0 のとき死亡とみなす。リスポーンまで true。</summary>
    public bool IsDead => Health == 0;

    /// <summary>現在位置。</summary>
    public WorldPos Position { get; set; }

    /// <summary>
    /// 体力を amount だけ減らす。0 未満にはならない（死亡判定はしない）。
    /// amount が 0 以下のときは何もしない（このメソッドで回復はできない）。
    /// </summary>
    public void ReduceHealth(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        // 引き算の前に比較し、int.MinValue などでの溢れを避ける。
        Health = amount >= Health ? 0 : Health - amount;
    }

    /// <summary>体力を初期値に戻し、位置をリスポーン地点へ移す。</summary>
    public void Respawn()
    {
        Health = InitialHealth;
        Position = RespawnPosition;
    }
}
