using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace DeltaruneChinesePatcherAvalonia.Services;

/// <summary>
/// 外部工具管理：7-Zip 与 XDelta3 的路径选择、存在性与 SHA256 校验。
/// 对应 Godot 版 externals_hash / available_externals 逻辑。
/// </summary>
public static class ExternalTools
{
    public static string XDelta3 { get; private set; } = DefaultXDeltaPath();
    public static string SevenZip { get; private set; } = Default7ZipPath();

    public static bool UseInstalledXDelta { get; set; }
    public static bool UseInstalled7Zip { get; set; }
    public static string XDeltaOverride { get; set; } = "";
    public static string SevenZipOverride { get; set; } = "";

    static readonly string[] Available7Zip = ["7z", "7zip", "7-zip", "7zr", "7za", "7zz"];
    static readonly string[] AvailableXDelta = ["xdelta", "xdelta3"];

    static readonly Dictionary<string, string> ExternalsHash = new()
    {
        { Path.Combine(AppPaths.BaseDir, "externals/7zip/7z"), "20df89e993594c1bb7686f125dabe1acc56c109fb1d9b40435ea5fcbc1ca3453" },
        { Path.Combine(AppPaths.BaseDir, "externals/7zip/7z.exe"), "56b8cc9f4971cef253644fafe54063ed7fdca551d4dee0f8c6baa81b855acd72" },
        { Path.Combine(AppPaths.BaseDir, "externals/7zip/7z_mac"), "" }, // 保留用于文件存在检测
        { Path.Combine(AppPaths.BaseDir, "externals/xdelta3/xdelta3"), "7598709e2a13869d7538602ecc3e0bef931be380680ef521710ff27930182436" },
        { Path.Combine(AppPaths.BaseDir, "externals/xdelta3/xdelta3.exe"), "8a3f91bdbcc3e8ea3f727937673bf6c46abaa7d0aa4eae475b9733302ebc6674" },
        { Path.Combine(AppPaths.BaseDir, "externals/xdelta3/xdelta3_mac"), "" }, // 保留用于文件存在检测
    };

    static string DefaultXDeltaPath()
    {
        var os = GamePathFinder.OsName;
        var file = os switch
        {
            "Windows" => "xdelta3.exe",
            "macOS" => "xdelta3_mac",
            _ => "xdelta3",
        };
        return Path.Combine(AppPaths.BaseDir, "externals/xdelta3", file);
    }

    static string Default7ZipPath()
    {
        var os = GamePathFinder.OsName;
        var file = os switch
        {
            "Windows" => "7z.exe",
            "macOS" => "7z_mac",
            _ => "7z",
        };
        return Path.Combine(AppPaths.BaseDir, "externals/7zip", file);
    }

    public static void ResetDefaults()
    {
        XDelta3 = DefaultXDeltaPath();
        SevenZip = Default7ZipPath();
    }

    /// <summary>若启用了“优先使用系统安装的工具”，则在 PATH 中查找。</summary>
    public static void TryFindInstalledTools()
    {
        if (UseInstalled7Zip)
        {
            foreach (var name in Available7Zip)
            {
                LogService.Log("Checking " + name);
                var found = FindInPath(name);
                LogService.Log($"The result of \"{(OperatingSystem.IsWindows() ? $"where {name}" : $"command -v {name}")}\": {(found != null ? "found" : "not found")}");
                if (found != null)
                {
                    SevenZip = found;
                    LogService.Log("Found " + found);
                    break;
                }
            }
        }

        if (UseInstalledXDelta)
        {
            foreach (var name in AvailableXDelta)
            {
                LogService.Log("Checking " + name);
                var found = FindInPath(name);
                LogService.Log($"The result of \"{(OperatingSystem.IsWindows() ? $"where {name}" : $"command -v {name}")}\": {(found != null ? "found" : "not found")}");
                if (found != null)
                {
                    XDelta3 = found;
                    LogService.Log("Found " + found);
                    break;
                }
            }
        }
    }

    static string? FindInPath(string name)
    {
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in path.Split(Path.PathSeparator))
        {
            if (string.IsNullOrEmpty(dir)) continue;
            try
            {
                var candidate = Path.Combine(dir.Trim(), name + (OperatingSystem.IsWindows() ? ".exe" : ""));
                if (File.Exists(candidate)) return candidate;
            }
            catch { /* 忽略非法路径 */ }
        }
        return null;
    }

    public static void ApplyOverrides()
    {
        if (!string.IsNullOrEmpty(XDeltaOverride))
        {
            XDelta3 = XDeltaOverride;
            LogService.Log("XDelta3 path was overridden to " + XDelta3);
        }
        if (!string.IsNullOrEmpty(SevenZipOverride))
        {
            SevenZip = SevenZipOverride;
            LogService.Log("7-Zip path was overridden to " + SevenZip);
        }
    }

    /// <summary>校验当前使用的 7z/xdelta 是否存在。返回 false 表示缺失。</summary>
    public static bool CheckExistence()
    {
        foreach (var path in ExternalsHash.Keys)
        {
            var is7z = Path.GetFileName(path).Contains("7z");
            var isXdelta = Path.GetFileName(path).Contains("xdelta3");
            var isInUse = (is7z && SevenZip == path) || (isXdelta && XDelta3 == path);
            if (!isInUse) continue;

            LogService.Log($"Checking existence of {path}");
            if (!File.Exists(path))
            {
                LogService.Log("Unable to find " + path);
                return false;
            }
            LogService.Log($"Found {path}");
        }
        return true;
    }

    /// <summary>校验当前使用的 7z/xdelta 的 SHA256。返回 false 表示不符。</summary>
    public static bool CheckHash(bool bypass)
    {
        if (bypass || GamePathFinder.OsName == "macOS")
        {
            LogService.Log($"Sha256 check {(GamePathFinder.OsName == "macOS" ? "disabled on macOS" : "bypassed")}.");
            return true;
        }

        foreach (var path in ExternalsHash.Keys)
        {
            var is7z = Path.GetFileName(path).Contains("7z");
            var isXdelta = Path.GetFileName(path).Contains("xdelta3");
            var isInUse = (is7z && SevenZip == path) || (isXdelta && XDelta3 == path);
            if (!isInUse || !File.Exists(path)) continue;
            if (string.IsNullOrEmpty(ExternalsHash[path])) continue; // mac 版无哈希，仅存在性检测

            LogService.Log($"Checking hash of {path}");
            var actual = Sha256(path);
            if (!string.Equals(actual, ExternalsHash[path], StringComparison.OrdinalIgnoreCase))
            {
                LogService.Log(actual + " != " + ExternalsHash[path]);
                return false;
            }
            LogService.Log("Hash matched: " + ExternalsHash[path]);
        }
        LogService.Log("Sha256 check all passed.");
        return true;
    }

    public static string Sha256(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
        }
        catch
        {
            return "";
        }
    }

    /// <summary>杀死正在运行的 7z/xdelta 进程（Windows 用 taskkill，其他平台 killall）。</summary>
    public static async System.Threading.Tasks.Task KillExternalsAsync()
    {
        var names = Available7Zip.Concat(AvailableXDelta).ToList();
        foreach (var name in names)
        {
            try
            {
                if (OperatingSystem.IsWindows())
                {
                    RunDetached("taskkill", "/f /im " + name + ".exe");
                }
                else
                {
                    RunDetached("killall", name);
                }
            }
            catch (Exception exc)
            {
                LogService.Log("Exception when killing " + name + ": " + exc, LogLevel.Exception);
            }

            while (Process.GetProcessesByName(name + (OperatingSystem.IsWindows() ? ".exe" : "")).Length > 0)
            {
                await System.Threading.Tasks.Task.Delay(100);
            }
        }
    }

    static void RunDetached(string fileName, string arguments)
    {
        try
        {
            var psi = new ProcessStartInfo(fileName, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            Process.Start(psi);
        }
        catch (Exception exc)
        {
            LogService.Log("Failed to run " + fileName + " " + arguments + ": " + exc, LogLevel.Exception);
        }
    }
}
