using System;
using System.IO;
using Godot;
using SandBox.Core;

namespace SandBox.GodotLayer;

/// <summary>
/// 捕まらなかった例外を log に残す（Issue #322）。落ちる前に 1 回だけ書き、例外は呼び出し元へ再スローする。
/// 書き先は user://logs/game.log（追記のみ。回転は未実装）。書けなくても例外の扱いは変えない。
/// </summary>
public static class GameLog
{
    private const string FileName = "game.log";

    /// <summary>未捕捉の例外を記録する。記録に失敗しても何も投げない（元の例外を優先するため）。</summary>
    public static void RecordUnhandled(string where, Exception e)
    {
        var text = CrashLogText.Describe(where, e, DateTime.UtcNow);
        GD.PushError(text);
        try
        {
            var dir = ProjectSettings.GlobalizePath("user://logs");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, FileName), text + "\n");
        }
        catch (Exception io) when (io is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"未捕捉の例外を log に書けなかった: {io.Message}");
        }
    }
}
