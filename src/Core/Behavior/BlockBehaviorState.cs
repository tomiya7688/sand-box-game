namespace SandBox.Core;

/// <summary>ブロック1つ分の動きの状態（保存対象）。</summary>
public readonly record struct BlockBehaviorState(
    string CurrentState,
    int TicksInState,
    bool InteractPending,
    int ReceivedSignal);
