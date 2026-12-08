using System;
using System.IO;

namespace DeckOverview;

/// 证据日志：同时写 godot.log 和 %APPDATA%/SlayTheSpire2/logs/DeckOverview/spike0.log。
public static class SpikeLog
{
    private static readonly object Gate = new();
    public static string Dir = "";
    public static string Path = "";

    public static void Open()
    {
        try
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            Dir = System.IO.Path.Combine(appData, "SlayTheSpire2", "logs", "DeckOverview");
            Directory.CreateDirectory(Dir);
            Path = System.IO.Path.Combine(Dir, "spike0.log");
            System.IO.File.WriteAllText(Path, $"{DateTime.Now:O} [start]\n");
        }
        catch { /* 日志失败不致命 */ }
    }

    public static void Info(string msg)
    {
        try { Godot.GD.Print("[DeckOverview] " + msg); } catch { }
        try
        {
            if (Path.Length == 0) return;
            lock (Gate) System.IO.File.AppendAllText(Path, $"{DateTime.Now:HH:mm:ss.fff} {msg}\n");
        }
        catch { }
    }
}
