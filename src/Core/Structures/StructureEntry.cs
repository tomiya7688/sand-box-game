namespace SandBox.Core;

/// <summary>一覧の 1 件。Id は "user:名前" か "<mod フォルダ名>:名前"。</summary>
public sealed record StructureEntry(string Id, string DisplayName, StructureTemplate Template, bool IsReadOnly);
