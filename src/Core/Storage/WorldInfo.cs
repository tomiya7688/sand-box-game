namespace SandBox.Core;

/// <summary>ワールド全体の保存情報。チャンク以外で再開に必要な最小限の値。</summary>
public sealed record WorldInfo(long Seed, double PlayerX, double PlayerY, double PlayerZ, long TickCount);
