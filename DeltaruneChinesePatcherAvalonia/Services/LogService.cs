using System;
using System.Collections.Generic;
using System.Text;

namespace DeltaruneChinesePatcherAvalonia.Services;

/// <summary>日志级别，对应 Godot 版的 PrintLog type。</summary>
public enum LogLevel
{
    Info = 0,
    Warning = 1,
    Exception = 2,
}

/// <summary>
/// 日志服务：保存全部输出行并通知 UI 更新日志窗口。
/// </summary>
public static class LogService
{
    public static event Action<string, LogLevel>? LogAdded;

    static readonly List<string> _output = [];

    public static IReadOnlyList<string> Output => _output;

    public static void Clear() => _output.Clear();

    public static void Log(string text, LogLevel level = LogLevel.Info)
    {
        var prefix = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}/{(level switch { LogLevel.Warning => "Warning", LogLevel.Exception => "Exception", _ => "Info" })}] ";
        var line = prefix + text;
        _output.Add(line);
        LogAdded?.Invoke(line, level);
    }

    public static void Log(params object?[] what)
    {
        var sb = new StringBuilder();
        foreach (var item in what) sb.Append(item?.ToString() ?? "");
        Log(sb.ToString());
    }

    public static string GetLogText()
    {
        var sb = new StringBuilder();
        foreach (var line in _output)
        {
            sb.Append(line.Trim('\r', '\n')).Append('\n');
        }
        return sb.ToString();
    }
}
