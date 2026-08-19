using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Gameloop.Vdf;
using Gameloop.Vdf.Linq;
using Microsoft.Win32;

namespace DeltaruneChinesePatcherAvalonia.Services;

/// <summary>
/// 查找 DELTARUNE / DELTARUNEdemo 的 Steam 安装路径。
/// 对应 Godot 版 FindGamePath：注册表 + libraryfolders.vdf + 平台默认路径。
/// </summary>
public static class GamePathFinder
{
    // Steam AppID：完整版 1671210，Demo 1690940
    const string FullAppId = "1671210";
    const string DemoAppId = "1690940";

    public static string OsName { get; set; } = DetectOsName();
    public static string OsShort => OsName == "macOS" ? "mac" : "windows";

    static string DetectOsName()
    {
        if (OperatingSystem.IsWindows()) return "Windows";
        if (OperatingSystem.IsMacOS()) return "macOS";
        if (OperatingSystem.IsLinux()) return "Linux";
        return "Windows";
    }

    static string HomePath => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    static string DefaultLibraryFoldersPath => OsName switch
    {
        "Windows" => "{STEAMPATH}/steamapps/libraryfolders.vdf",
        "macOS" => HomePath + "/Library/Application Support/Steam/steamapps/libraryfolders.vdf",
        _ => HomePath + "/.local/share/Steam/steamapps/libraryfolders.vdf",
    };

    static string DefaultGamePath(bool demo) => OsName switch
    {
        "Windows" => "{STEAMPATH}/steamapps/common/DELTARUNE" + (demo ? "demo" : ""),
        "macOS" => HomePath + "/Library/Application Support/Steam/steamapps/common/DELTARUNE" + (demo ? "demo" : "")
            + "/DELTARUNE.app/Contents/Resources",
        _ => HomePath + "/.local/share/Steam/steamapps/common/DELTARUNE" + (demo ? "demo" : ""),
    };

    /// <summary>查找游戏路径；未找到完整版时回退查找 demo。</summary>
    public static string FindGamePath(string ver = "deltarune")
    {
        var isDemo = ver == "deltarune_demo";
        var gamePath = FindGamePathInternal(isDemo);
        if (!isDemo && string.IsNullOrEmpty(gamePath))
        {
            gamePath = FindGamePathInternal(true);
        }
        return gamePath;
    }

    static string FindGamePathInternal(bool isDemo)
    {
        var steampath = "";
        if (OperatingSystem.IsWindows())
        {
            steampath = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) + "/Steam";
        }

        var gamePath = DefaultGamePath(isDemo).Replace("{STEAMPATH}", steampath);
        if (Directory.Exists(gamePath))
        {
            LogService.Log("Found " + gamePath);
            return gamePath;
        }

        gamePath = "";
        // Windows 读取注册表获取 Steam 目录
        if (OperatingSystem.IsWindows())
        {
            var libFoldersDefault = DefaultLibraryFoldersPath.Replace("{STEAMPATH}", steampath);
            try
            {
                using var regkey = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
                if (regkey != null)
                {
                    var steamPathValue = regkey.GetValue("SteamPath")?.ToString()?.Replace("\\", "/");
                    if (!string.IsNullOrEmpty(steamPathValue))
                    {
                        steampath = steamPathValue;
                    }
                }
            }
            catch (Exception exc)
            {
                LogService.Log("Exception when reading Steam registry: " + exc, LogLevel.Exception);
            }
            var libFolders = DefaultLibraryFoldersPath.Replace("{STEAMPATH}", steampath);
            gamePath = ParseLibraryFolders(libFolders, isDemo) ?? ParseLibraryFolders(libFoldersDefault, isDemo) ?? "";
        }
        else
        {
            gamePath = ParseLibraryFolders(DefaultLibraryFoldersPath.Replace("{STEAMPATH}", steampath), isDemo) ?? "";
        }

        return gamePath;
    }

    static string? ParseLibraryFolders(string libraryFoldersPath, bool isDemo)
    {
        if (!File.Exists(libraryFoldersPath)) return null;
        LogService.Log("Reading " + libraryFoldersPath);
        try
        {
            var text = File.ReadAllText(libraryFoldersPath);
            var vdf = VdfConvert.Deserialize(text);
            if (vdf.Value is not VObject root) return null;

            var appId = isDemo ? DemoAppId : FullAppId;
            foreach (var prop in root.Properties())
            {
                if (prop.Value is not VObject folder) continue;
                var apps = folder["apps"] as VObject;
                if (apps == null || !apps.ContainsKey(appId)) continue;
                var libPath = folder["path"]?.ToString()?.Replace("\\", "/");
                if (string.IsNullOrEmpty(libPath)) continue;

                var gamePath = libPath + "/steamapps/common/DELTARUNE" + (isDemo ? "demo" : "")
                    + (OsName == "macOS" ? "/DELTARUNE.app/Contents/Resources" : "");
                if (Directory.Exists(gamePath))
                {
                    LogService.Log("Found " + gamePath);
                    return gamePath;
                }
            }
        }
        catch (Exception exc)
        {
            LogService.Log("Exception when parsing libraryfolders.vdf: " + exc, LogLevel.Exception);
        }
        return null;
    }
}
