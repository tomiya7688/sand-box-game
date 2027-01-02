namespace SandBox.Core;

/// <summary>
/// mods と絵を置くフォルダ。エディタ・開発時はプロジェクトの直下。
/// 出力した実行ファイルでは .pck の中を System.IO で読めないので、実行ファイルの横
/// （macOS はアプリの Contents/Resources）に置く（#532）。
/// </summary>
public static class ContentRoot
{
    public static string Resolve(bool isExported, bool isMacOS, string executablePath, string projectRoot)
    {
        if (!isExported) return projectRoot;
        var dir = Path.GetDirectoryName(Path.GetFullPath(executablePath))!;
        return isMacOS ? Path.GetFullPath(Path.Combine(dir, "..", "Resources")) : dir;
    }
}
