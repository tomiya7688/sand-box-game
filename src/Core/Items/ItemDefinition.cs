namespace SandBox.Core;

/// <summary>アイテムの定義。Name は「名前空間:名前」、PlacesBlock は設置するブロックの数値ID（なければ null）。</summary>
public record ItemDefinition(string Name, ushort? PlacesBlock);
