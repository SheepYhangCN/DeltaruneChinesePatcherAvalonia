using System;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace DeltaruneChinesePatcherAvalonia.Services;

/// <summary>
/// macOS 隔离检测：AppTranslocation 与 com.apple.quarantine xattr。
/// 对应 Godot 版 _Ready 中的 macOS 检测逻辑。
/// </summary>
public static class MacQuarantine
{
    /// <summary>是否被 AppTranslocation 隔离。</summary>
    public static bool HasAppTranslocation(string execPath)
    {
        return Regex.IsMatch(execPath, "^/private/var/folders/(?:[^/]+/)+AppTranslocation/[0-9a-fA-F-]+/");
    }

    /// <summary>
    /// 检查 com.apple.quarantine xattr。
    /// 返回 (检测到与否, 来源应用名, 隔离日期字符串)。
    /// </summary>
    public static (bool detected, string app, string date) CheckQuarantine(string execPath)
    {
        if (!OperatingSystem.IsMacOS()) return (false, "", "");

        try
        {
            var psi = new ProcessStartInfo("/usr/bin/xattr", "-p com.apple.quarantine \"" + execPath + "\"")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var proc = Process.Start(psi);
            if (proc == null) return (false, "", "");
            var stdout = proc.StandardOutput.ReadToEnd();
            var stderr = proc.StandardError.ReadToEnd();
            proc.WaitForExit();

            var hasQuarantine = proc.ExitCode == 0 && !string.IsNullOrEmpty(stdout.Trim());
            if (!hasQuarantine)
            {
                LogService.Log("macOS quarantine xattr: Not detected" + (stderr.Trim() != "" ? " - " + stderr.Trim() : ""));
                return (false, "", "");
            }

            var detail = stdout.Trim();
            LogService.Log("macOS quarantine xattr: Detected (Raw: " + detail + ")");

            string app = "";
            string date = "";
            var parts = detail.Split(';');
            if (parts.Length >= 3 && long.TryParse(parts[1], System.Globalization.NumberStyles.HexNumber, null, out var ts))
            {
                app = parts[2];
                date = DateTimeOffset.FromUnixTimeSeconds(ts).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
                LogService.Log("macOS quarantine xattr: Detected (App: " + app + ", Date: " + date + ")");
            }
            return (true, app, date);
        }
        catch (Exception exc)
        {
            LogService.Log("Exception when checking com.apple.quarantine: " + exc, LogLevel.Exception);
            return (false, "", "");
        }
    }
}
