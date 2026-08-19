using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DeltaruneChinesePatcherAvalonia.Services;

/// <summary>
/// 应用路径相关：安装器所在目录、patch 文件检测、game_path.txt 持久化。
/// 对应 Godot 版的 GetGameDirPath / patch 检测逻辑。
/// </summary>
public static class AppPaths
{
    /// <summary>安装器（exe）所在目录，即游戏路径 / patch / externals 等的根目录。</summary>
    public static string BaseDir { get; } = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, '/');

    public static string GamePathFile => GetGameDirPath("game_path.txt");

    public static string PatchDir { get; private set; } = GetGameDirPath("patch");
    public static string PatchVer { get; private set; } = "locNotFound";
    public static string DemoPatchDir { get; private set; } = GetGameDirPath("patch");
    public static string DemoPatchVer { get; private set; } = "";

    /// <summary>检测安装器目录下的 patch_* 文件（完整版与 demo 版）。</summary>
    public static void DetectPatchFiles()
    {
        PatchDir = GetGameDirPath("patch");
        PatchVer = "locNotFound";
        DemoPatchDir = GetGameDirPath("patch");
        DemoPatchVer = "";

        foreach (var file in Directory.GetFiles(BaseDir))
        {
            var name = Path.GetFileName(file);
            if (!name.StartsWith("patch_", StringComparison.Ordinal)) continue;

            if (name.Contains("demo", StringComparison.OrdinalIgnoreCase))
            {
                DemoPatchDir = file;
                DemoPatchVer = Path.GetFileNameWithoutExtension(file).Split('_')[^1];
                LogService.Log("Found demo patch file " + DemoPatchDir);
                continue;
            }

            PatchDir = file;
            PatchVer = Path.GetFileNameWithoutExtension(file).Split('_')[^1];
            // 1225 check
            var now = DateTime.Now;
            if (PatchVer == "1225" && now.Month == 12 && now.Day == 25)
            {
                PatchVer = "■■■■";
            }
            LogService.Log("Found patch file " + PatchDir);
        }
    }

    /// <summary>是否为自解压运行（exe 位于临时目录）。</summary>
    public static bool IsSelfExtract =>
        OperatingSystem.IsWindows() &&
        BaseDir.Replace('\\', '/').Contains(Path.GetTempPath().TrimEnd('\\').Replace('\\', '/'), StringComparison.OrdinalIgnoreCase);

    public static string GetGameDirPath(string str = "")
        => string.IsNullOrEmpty(str) ? BaseDir : Path.Combine(BaseDir, str);

    /// <summary>读取上次保存的游戏路径。</summary>
    public static string ReadSavedGamePath()
    {
        try
        {
            if (File.Exists(GamePathFile))
            {
                return File.ReadAllText(GamePathFile).Trim();
            }
        }
        catch (Exception exc)
        {
            LogService.Log("Exception when reading game_path.txt: " + exc, LogLevel.Exception);
        }
        return "";
    }

    public static void SaveGamePath(string path)
    {
        try
        {
            File.WriteAllText(GamePathFile, path);
        }
        catch (Exception exc)
        {
            LogService.Log("Exception when saving game_path.txt: " + exc, LogLevel.Exception);
        }
    }

    /// <summary>查找目录中名字含 readme 的文件（非 .md）。</summary>
    public static string? FindReadmeFile()
    {
        foreach (var file in Directory.GetFiles(BaseDir))
        {
            var name = Path.GetFileName(file);
            if (name.ToLower().Contains("readme") && !name.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
            {
                return file;
            }
        }
        return null;
    }

    /// <summary>清理未完成的下载缓存文件。</summary>
    public static void CleanupTempDownloads()
    {
        foreach (var file in Directory.GetFiles(BaseDir))
        {
            var name = Path.GetFileName(file);
            if (name.StartsWith("_downloadingtemp_", StringComparison.Ordinal))
            {
                try
                {
                    File.Delete(file);
                    LogService.Log("Removed " + file);
                }
                catch (Exception exc)
                {
                    LogService.Log("Failed to remove " + file + ": " + exc, LogLevel.Exception);
                }
            }
        }
    }

    /// <summary>从补丁文件中检测章节（chapter\d+\.xdelta）。目录不存在时返回空数组（对应 Godot DirAccess 行为）。</summary>
    public static string[] DetectChapters(string extractedDir)
    {
        if (!Directory.Exists(extractedDir)) return [];
        return Directory.GetFiles(extractedDir)
            .Select(Path.GetFileName)
            .Where(f => Regex.IsMatch(f ?? "", @"^chapter\d+\.xdelta$"))
            .Select(f => f![..^".xdelta".Length]["chapter".Length..])
            .ToArray();
    }
}
