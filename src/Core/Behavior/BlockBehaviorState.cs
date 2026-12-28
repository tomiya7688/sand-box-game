namespace SandBox.Core;

/// <summary>
/// ブロック1つ分の動きの状態（保存対象）。
/// SignText は看板の文字（空なら空文字）。保存形式 v4 から書く（空でも書く）。
/// </summary>
public readonly record struct BlockBehaviorState(
    string CurrentState,
    int TicksInState,
    bool InteractPending,
    int ReceivedSignal,
    string SignText = "");
