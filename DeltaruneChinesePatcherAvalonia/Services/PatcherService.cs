using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace DeltaruneChinesePatcherAvalonia.Services;

/// <summary>路径校验结果。</summary>
public enum PathCheckStatus
{
    ValidFull,
    ValidDemo,
    InvalidFile,
    InvalidExists,
    InvalidSame,
    InvalidUT,
    Invalid,
}

/// <summary>路径校验结果对象。</summary>
public record PathCheckResult(bool Exists, bool IsDemo, PathCheckStatus Status, bool OnlyFoundBackup);

/// <summary>补丁完成事件参数。</summary>
public record PatchFinishResult(bool Success, string InfoKey, string UsedTime, bool ShowLog, (double Width, double Height)? PopupSize = null);

/// <summary>
/// 核心补丁逻辑：对应 Godot 版 Main.cs 的 Patch / Unpatch / PathCheck /
/// RestoreData / MoveAfterExtracted / Ending / PatchResultHandler。
/// 通过事件与 UI 通信。
/// </summary>
public class PatcherService
{
    public const int TooLongTime = 45;

    // advanced options
    public bool BypassHash { get; set; }
    public bool BypassTooLong { get; set; }
    public bool BypassSamePath { get; set; }
    public bool BypassRestoreWhenFailed { get; set; }
    public int ForcePatch { get; set; } // 0=disabled, 1=full, 2=demo

    string[] chapters = [];
    int patchCountExceptChapters = 0;
    bool usedFallback = false;      // ws3917 - 是否使用了备用安装补丁
    bool patchFailed = false;       // ws3917 - 补丁安装失败的信号
    bool patchFailedInvalid = false;
    int patchedCount = 0;
    DateTime startTime = DateTime.MinValue;
    bool patchingDemo = false;
    public bool OnlyFoundBackup { get; private set; }
    public string DataName => GamePathFinder.OsName == "macOS" ? "game.ios" : "data.win";

    /// <summary>补丁完成（成功或失败）后触发，携带最终信息 key 与耗时。</summary>
    public event Action<PatchFinishResult>? PatchFinished;

    public PatcherService()
    {
    }

    // ---------- 路径处理 ----------

    public static string PathTrim(string originalPath)
    {
        var finalPath = originalPath.Replace("\\", "/").Trim('"', '\'').TrimEnd('/');

        if (!OperatingSystem.IsWindows() && finalPath.StartsWith("~/", StringComparison.Ordinal))
        {
            LogService.Log("Non-Windows Home Directory Processing");
            var homePath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            finalPath = homePath + finalPath[1..];
        }
        if (GamePathFinder.OsName == "macOS")
        {
            if (finalPath.EndsWith("/DELTARUNE", StringComparison.Ordinal))
            {
                finalPath += "/DELTARUNE.app/Contents/Resources";
            }
            else if (finalPath.EndsWith(".app", StringComparison.Ordinal))
            {
                finalPath += "/Contents/Resources";
            }
            else if (finalPath.EndsWith("/Contents", StringComparison.Ordinal))
            {
                finalPath += "/Resources";
            }
        }

        LogService.Log($"Final game path: {finalPath}");
        return finalPath;
    }

    /// <summary>校验 DELTARUNE 路径。patching=true 时失败会直接触发补丁失败结果。</summary>
    public PathCheckResult PathCheck(string path, bool patching = false)
    {
        path = PathTrim(path);
        // file check
        if (File.Exists(path))
        {
            if (patching) FailPath(patching);
            return new PathCheckResult(false, false, PathCheckStatus.InvalidFile, false);
        }
        // path check
        if (!Directory.Exists(path))
        {
            if (patching) FailPath(patching);
            return new PathCheckResult(false, false, PathCheckStatus.InvalidExists, false);
        }
        // same path check
        if (!BypassSamePath)
        {
            var patcherPath = AppPaths.BaseDir.Replace("\\", "/").TrimEnd('/');
            LogService.Log($"Target Path: {path}\nPatcher Path: {patcherPath}");
            if (string.Equals(path.TrimEnd('/'), patcherPath, StringComparison.OrdinalIgnoreCase))
            {
                if (patching) FailPath(patching);
                return new PathCheckResult(false, false, PathCheckStatus.InvalidSame, false);
            }
        }
        // UNDERTALE path check
        var pathLower = path.ToLower().TrimEnd('/');
        if (pathLower.EndsWith(".app", StringComparison.Ordinal))
        {
            pathLower = pathLower[..^4];
        }
        if (pathLower.EndsWith("undertale", StringComparison.Ordinal) || File.Exists(path + "/UNDERTALE.exe"))
        {
            if (patching) FailPath(patching);
            return new PathCheckResult(false, false, PathCheckStatus.InvalidUT, false);
        }

        var pathExists = true;
        OnlyFoundBackup = false;
        if (File.Exists(path + "/" + DataName))
        {
            LogService.Log("Found " + path + "/" + DataName);
        }
        else if (File.Exists(path + "/backup/" + DataName))
        {
            LogService.Log("Unable to find " + path + "/" + DataName + " but found " + path + "/backup/" + DataName);
            OnlyFoundBackup = true;
        }
        else
        {
            LogService.Log("Unable to find " + path + "/" + DataName);
            pathExists = false;
        }

        patchingDemo = true;
        if (pathExists)
        {
            foreach (var folder in Directory.GetDirectories(path))
            {
                var name = Path.GetFileName(folder);
                if (!name.StartsWith("chapter", StringComparison.Ordinal)) continue;

                if (File.Exists(folder + "/" + DataName))
                {
                    LogService.Log("Found " + folder);
                    patchingDemo = false;
                    break;
                }
                if (File.Exists(folder + "/backup/" + DataName))
                {
                    LogService.Log("Unable to find " + folder + " but found " + folder + "/backup");
                    patchingDemo = false;
                    OnlyFoundBackup = true;
                    break;
                }
            }
        }

        if (pathExists)
        {
            AppPaths.SaveGamePath(path);
            return new PathCheckResult(true, patchingDemo, patchingDemo ? PathCheckStatus.ValidDemo : PathCheckStatus.ValidFull, OnlyFoundBackup);
        }

        if (patching) FailPath(patching);
        return new PathCheckResult(false, false, PathCheckStatus.Invalid, OnlyFoundBackup);
    }

    void FailPath(bool patching)
    {
        if (patching)
        {
            FinishFailure("locPatchFailedPath", (DateTime.Now - startTime).TotalSeconds.ToString(), (640, 180));
        }
    }

    // ---------- 主流程 ----------

    /// <summary>开始一次补丁会话（记录起始时间，供失败耗时显示）。</summary>
    public void BeginSession()
    {
        startTime = DateTime.Now;
    }

    /// <summary>执行补丁安装。useBackup=true 表示先恢复备份再打补丁。</summary>
    public async Task Patch(string path, bool useBackup)
    {
        patchFailed = false;
        patchFailedInvalid = false;
        usedFallback = false;
        startTime = DateTime.Now;
        patchedCount = 0;
        OnlyFoundBackup = false;

        // demo override
        if (ForcePatch > 0)
        {
            patchingDemo = ForcePatch == 2;
        }

        LogService.Clear();
        LogService.Log("Patch at " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        LogService.Log("Patching " + (patchingDemo ? AppPaths.DemoPatchDir : AppPaths.PatchDir) + " onto " + path);
        LogService.Log("Patching patch " + (patchingDemo ? AppPaths.DemoPatchVer : AppPaths.PatchVer) + " with patcher v" + GitHubApi.PatcherVersion);

        var check = PathCheck(path, true);
        if (!check.Exists) return; // PatchResultHandler 已在 PathCheck 中触发

        // chmod 加权限
        if (GamePathFinder.OsName is "macOS" or "Linux")
        {
            foreach (var tool in new[] { ExternalTools.XDelta3, ExternalTools.SevenZip })
            {
                if (tool.Contains('/') || tool.Contains('\\'))
                {
                    RunDetached("chmod", "+x \"" + tool + "\"");
                    LogService.Log($"chmod +x {tool}");
                }
            }
        }

        // 外部程序检查
        ExternalTools.TryFindInstalledTools();
        ExternalTools.ApplyOverrides();

        // 存在性检查
        if (!ExternalTools.CheckExistence())
        {
            FinishFailure("locPatchFailedNotExists", (DateTime.Now - startTime).TotalSeconds.ToString(), (640, 360));
            return;
        }
        // hash 检查
        if (!ExternalTools.CheckHash(BypassHash))
        {
            FinishFailure("locPatchFailedSha256", (DateTime.Now - startTime).TotalSeconds.ToString(), (640, 360));
            return;
        }

        // 解压
        LogService.Log("Extracting...");
        var tempPath = Path.Combine(AppPaths.BaseDir, "ExtractTemp");
        var patchFile = patchingDemo ? AppPaths.DemoPatchDir : AppPaths.PatchDir;
        var extractArgs = $"x \"{patchFile}\" -o\"{tempPath}\" -aoa -y";
        LogService.Log($"{ExternalTools.SevenZip} {extractArgs}");
        var stime7z = DateTime.Now;
        var (exitCode, output) = RunProcessCaptured(ExternalTools.SevenZip, extractArgs);
        // 记录 7z 输出（含成功标志 "Everything is Ok"），Ending() 依赖它判断解压成功
        if (!string.IsNullOrEmpty(output))
        {
            foreach (var line in output.Replace("\r", "").Split('\n'))
            {
                if (!string.IsNullOrWhiteSpace(line)) LogService.Log(line);
            }
        }
        LogService.Log($"7z exit code: {exitCode}, elapsed {(DateTime.Now - stime7z).TotalSeconds}s");

        // 检查补丁内包含章节
        chapters = AppPaths.DetectChapters(tempPath);
        foreach (var ch in chapters) LogService.Log("Chapter detected: " + ch);

        if (useBackup)
        {
            // 恢复备份
            if (Directory.Exists(path + "/backup"))
            {
                await RestoreData(path);
            }
        }
        else
        {
            await ExternalTools.KillExternalsAsync();
            MoveToTrash(path + "/backup");
            await WaitUntilGone(path + "/backup");
            LogService.Log("Removed " + path + "/backup");
        }

        MoveAfterExtracted(tempPath, "", path);
        await Task.Delay(100);
        MoveToTrash(tempPath);
        await WaitUntilGone(tempPath);
        LogService.Log(tempPath);

        // 写入备份版本
        try
        {
            Directory.CreateDirectory(path + "/backup");
            File.WriteAllText(path + "/backup/version", patchingDemo ? AppPaths.DemoPatchVer : AppPaths.PatchVer);
        }
        catch (Exception exc)
        {
            LogService.Log("Failed to write backup/version: " + exc, LogLevel.Exception);
        }

        // 备份 data
        if (File.Exists(path + "/main.xdelta") && File.Exists(path + "/" + DataName))
        {
            File.Move(path + "/" + DataName, path + "/backup/" + DataName);
            LogService.Log("Renamed " + path + "/" + DataName + " to " + path + "/backup/" + DataName);
        }
        foreach (var chapter in chapters)
        {
            var chapterDir = path + "/chapter" + chapter + "_" + GamePathFinder.OsShort;
            if (File.Exists(path + "/chapter" + chapter + ".xdelta") && File.Exists(chapterDir + "/" + DataName))
            {
                Directory.CreateDirectory(path + "/backup/chapter" + chapter + "_" + GamePathFinder.OsShort);
                File.Move(chapterDir + "/" + DataName, path + "/backup/chapter" + chapter + "_" + GamePathFinder.OsShort + "/" + DataName);
                LogService.Log("Renamed " + chapterDir + "/" + DataName + " to " + path + "/backup/chapter" + chapter + "_" + GamePathFinder.OsShort + "/" + DataName);
            }
        }

        // Patch
        if (patchingDemo)
        {
            patchedCount = chapters.Length;
        }
        patchCountExceptChapters = 0;

        if (File.Exists(path + "/main.xdelta"))
        {
            patchCountExceptChapters += 1;
            LogService.Log("Patching main data");
            if (File.Exists(path + "/" + DataName))
            {
                File.Delete(path + "/" + DataName);
                LogService.Log("Removed " + path + "/" + DataName);
            }
            var args = $"-f -d -v -s \"{path}/backup/{DataName}\" \"{path}/main.xdelta\" \"{path}/{DataName}\"";
            LogService.Log($"{ExternalTools.XDelta3} {args}");
            StartXDelta(path, args, $"{path}/backup/{DataName}", $"{path}/{DataName}", "main_");
        }

        if (!patchingDemo)
        {
            foreach (var chapter in chapters)
            {
                if (File.Exists(path + "/chapter" + chapter + ".xdelta"))
                {
                    LogService.Log("Patching chapter" + chapter + " data");
                    var chapterDir = path + "/chapter" + chapter + "_" + GamePathFinder.OsShort;
                    if (File.Exists(chapterDir + "/" + DataName))
                    {
                        File.Delete(chapterDir + "/" + DataName);
                        LogService.Log("Removed " + chapterDir + "/" + DataName);
                    }
                    var args = $"-f -d -v -s \"{path}/backup/chapter{chapter}_{GamePathFinder.OsShort}/{DataName}\" \"{path}/chapter{chapter}.xdelta\" \"{chapterDir}/{DataName}\"";
                    LogService.Log($"{ExternalTools.XDelta3} {args}");
                    StartXDelta(path, args, $"{path}/backup/chapter{chapter}_{GamePathFinder.OsShort}/{DataName}", $"{chapterDir}/{DataName}", $"chapter{chapter}_");
                }
            }
        }

        while (patchedCount < chapters.Length + patchCountExceptChapters && !patchFailed &&
               (DateTime.Now - startTime).TotalSeconds < TooLongTime)
        {
            await Task.Delay(100);
        }

        if (patchedCount >= chapters.Length + patchCountExceptChapters)
        {
            Ending();
            return;
        }
        if (patchFailed)
        {
            await ExternalTools.KillExternalsAsync();
            if (patchFailedInvalid)
            {
                FinishFailure("locPatchFailedInvalidInput", (DateTime.Now - startTime).TotalSeconds.ToString(), (640, 480));
            }
            else
            {
                Ending();
            }
            return;
        }
        if (!BypassTooLong && (DateTime.Now - startTime).TotalSeconds >= TooLongTime)
        {
            await ExternalTools.KillExternalsAsync();
            FinishFailure("locPatchFailedTakingTooLong", TooLongTime.ToString());
        }
    }

    void StartXDelta(string path, string args, string backupDataPath, string destPath, string fallbackNamePrefix)
    {
        var psi = new ProcessStartInfo
        {
            FileName = ExternalTools.XDelta3,
            Arguments = args,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
        proc.OutputDataReceived += (_, e) => { if (e.Data != null) LogService.Log(e.Data); };
        proc.ErrorDataReceived += (_, e) => { if (e.Data != null) LogService.Log(e.Data); };
        proc.Exited += (_, _) => OnXDeltaExited(proc, path, backupDataPath, destPath, fallbackNamePrefix);
        proc.Start();
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();
    }

    void OnXDeltaExited(Process originalProc, string path, string backupDataPath, string destPath, string fallbackNamePrefix)
    {
        // 进程已退出后 ProcessName 会抛 InvalidOperationException，这里固定用工具名记录
        LogService.Log($"xdelta3 exited with code {originalProc.ExitCode}");

        if (patchFailed) return;
        if (originalProc.ExitCode != 0)
        {
            LogService.Log($"{fallbackNamePrefix} xdelta3 failed. Attempting fallback...");
            var sha256Full = ExternalTools.Sha256(backupDataPath);
            if (sha256Full == "")
            {
                LogService.Log("No data file found.");
                patchFailed = true;
                return;
            }
            var shaPrefix = sha256Full[..8];
            var fallbackPatchPath = $"{path}/{fallbackNamePrefix}{shaPrefix}.xdelta";

            if (File.Exists(fallbackPatchPath))
            {
                LogService.Log($"Fallback patch found: {fallbackPatchPath}");
                if (File.Exists(destPath))
                {
                    File.Delete(destPath);
                }

                var fallbackArgs = $"-f -d -v -s \"{backupDataPath}\" \"{fallbackPatchPath}\" \"{destPath}\"";
                LogService.Log($"{ExternalTools.XDelta3} {fallbackArgs}");

                var fallbackProc = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = ExternalTools.XDelta3,
                        Arguments = fallbackArgs,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                    },
                    EnableRaisingEvents = true,
                };
                fallbackProc.OutputDataReceived += (_, e) =>
                {
                    if (e.Data == null) return;
                    LogService.Log(e.Data);
                    if (e.Data.Contains("XD3_INVALID_INPUT") || e.Data.Contains("BLAKE3 mismatch"))
                    {
                        patchFailedInvalid = true;
                    }
                };
                fallbackProc.ErrorDataReceived += (_, e) =>
                {
                    if (e.Data == null) return;
                    LogService.Log(e.Data);
                    if (e.Data.Contains("XD3_INVALID_INPUT") || e.Data.Contains("BLAKE3 mismatch"))
                    {
                        patchFailedInvalid = true;
                    }
                };
                fallbackProc.Exited += (_, _) =>
                {
                    if (fallbackProc.ExitCode == 0)
                    {
                        usedFallback = true; // 标一下不是正版游戏，用来结尾提示
                        Patched();
                    }
                    else
                    {
                        LogService.Log($"Fallback patch still FAILED for {shaPrefix}.");
                        patchFailed = true;
                    }
                };
                fallbackProc.Start();
                fallbackProc.BeginOutputReadLine();
                fallbackProc.BeginErrorReadLine();
            }
            else
            {
                LogService.Log($"No fallback patch found for {shaPrefix}.");
                patchFailed = true;
            }
        }
        else
        {
            Patched();
        }
    }

    void Patched()
    {
        patchedCount += 1;
        LogService.Log($"patched_count = {patchedCount - 1} + 1 = {patchedCount}");
    }

    // ---------- 结果处理 ----------

    void Ending()
    {
        var usedTime = DateTime.Now.Subtract(startTime).TotalSeconds.ToString();
        LogService.Log("Total elapsed " + usedTime + "s");

        var logtext = LogService.GetLogText();
        if ((logtext.Contains("XD3_INVALID_INPUT") || logtext.Contains("BLAKE3 mismatch")) && !usedFallback)
        {
            FinishFailure("locPatchFailedInvalidInput", usedTime, (640, 480));
        }
        else if (logtext.Contains("cannot find the path specified") || logtext.Contains("找不到指定的路径") ||
                 logtext.Contains("找不到指定的路徑") || logtext.Contains("No such file or directory"))
        {
            FinishFailure("locPatchFailedCantFind", usedTime, (640, 360));
        }
        else if (logtext.Contains("insufficient disk space") || logtext.Contains("磁盘空间不足") || logtext.Contains("磁碟空間不足"))
        {
            FinishFailure("locPatchFailedDiskSpace", usedTime, (640, 180));
        }
        else if (logtext.Contains("Can't open as archive: 1") || logtext.Contains("Cannot open the file as archive"))
        {
            FinishFailure("locPatchFailedCorrupted", usedTime, (640, 180));
        }
        else if (logtext.Replace("\r", "").Replace("\n", "").Replace(" ", "") == "Extracting...")
        {
            FinishFailure("locPatchFailedExternals" + (GamePathFinder.OsName == "macOS" ? "Mac" : ""), usedTime, (640, 360));
        }
        else if (GamePathFinder.OsName == "macOS" && logtext.Contains("AppTranslocation"))
        {
            FinishFailure("locPatchFailedQuarantined", usedTime, (640, 240));
        }
        else if ((GamePathFinder.OsName is "macOS" or "Linux") && logtext.ToLower().Contains("(required by "))
        {
            FinishFailure("locPatchFailedRequired", usedTime, (640, 360));
        }
        else if ((GamePathFinder.OsName is "macOS" or "Linux") && logtext.ToLower().Contains("permission denied"))
        {
            FinishFailure("locPatchFailedDenied", usedTime, (640, 360));
        }
        else if (!logtext.Contains("xdelta3: finished") || !logtext.Contains("Everything is Ok") ||
                 !logtext.Contains("it already matches the target of this patch") ||
                 (logtext.ToLower().Contains("error") && !logtext.Contains("wrong ELF class: ELFCLASS")))
        {
            FinishFailure("locPatchFailed", usedTime);
        }
        else
        {
            var resultKey = usedFallback ? "locPatchedFallback" : "locPatched";
            FinishSuccess(resultKey, usedTime);
        }
    }

    void FinishSuccess(string infoKey, string usedTime)
    {
        LogService.Log("Patched! Information: " + infoKey + ", Used time: " + usedTime + "s");
        PatchFinished?.Invoke(new PatchFinishResult(true, infoKey, usedTime, true, (480, 240)));
    }

    void FinishFailure(string infoKey, string usedTime, (double Width, double Height) popupSize = default)
    {
        LogService.Log("Patch failed! Information: " + infoKey + ", Used time: " + usedTime + "s");
        if (popupSize == default) popupSize = (480, 240);
        PatchFinished?.Invoke(new PatchFinishResult(false, infoKey, usedTime, true, popupSize));
    }

    /// <summary>补丁结束后清理游戏目录中的 .xdelta 文件。</summary>
    public void CleanupXDeltaFiles(string path)
    {
        try
        {
            foreach (var file in Directory.GetFiles(path))
            {
                if (file.EndsWith(".xdelta", StringComparison.OrdinalIgnoreCase))
                {
                    File.Delete(file);
                    LogService.Log("Removed " + file);
                }
            }
        }
        catch (Exception exc)
        {
            LogService.Log("Exception when cleaning xdelta files: " + exc, LogLevel.Exception);
        }
    }

    // ---------- 卸载补丁 ----------

    public async Task<(bool success, string infoKey)> Unpatch(string path)
    {
        if (!Directory.Exists(path + "/backup"))
        {
            return (false, "locNoBakDetected");
        }
        await RestoreData(path);
        return (true, "locUnpatched");
    }

    // ---------- 备份 / 还原 ----------

    public static async Task RestoreData(string path)
    {
        if (path == "") return;
        if (File.Exists(path + "/backup/version"))
        {
            File.Delete(path + "/backup/version");
        }
        if (Directory.Exists(path + "/backup"))
        {
            RestoreFolder(path + "/backup", path);
        }
        await ExternalTools.KillExternalsAsync();
        MoveToTrash(path + "/backup");
        await WaitUntilGone(path + "/backup");
        LogService.Log("Removed " + path + "/backup");
    }

    static void RestoreFolder(string path, string target)
    {
        foreach (var file in Directory.GetFiles(path))
        {
            var dest = Path.Combine(target, Path.GetFileName(file));
            try
            {
                File.Move(file, dest, true);
                LogService.Log("Renamed " + file + " to " + dest);
            }
            catch (Exception exc)
            {
                LogService.Log("Error happened when renaming " + file + " to " + dest + ": " + exc, LogLevel.Exception);
            }
        }
        foreach (var dir in Directory.GetDirectories(path))
        {
            var name = Path.GetFileName(dir);
            Directory.CreateDirectory(Path.Combine(target, name));
            RestoreFolder(dir, Path.Combine(target, name));
            try { Directory.Delete(dir); } catch { }
        }
    }

    /// <summary>递归移动解压目录中的文件到游戏目录，同名文件先移入 backup。</summary>
    static void MoveAfterExtracted(string dir, string relativeDir, string drsDir)
    {
        foreach (var subDir in Directory.GetDirectories(dir))
        {
            var name = Path.GetFileName(subDir);
            MoveAfterExtracted(subDir, relativeDir + name + "/", drsDir);
        }
        foreach (var file in Directory.GetFiles(dir))
        {
            var name = Path.GetFileName(file);
            var dest = drsDir + "/" + relativeDir + name;
            if (File.Exists(dest))
            {
                var backupDir = drsDir + "/backup/" + relativeDir;
                Directory.CreateDirectory(backupDir);
                File.Move(dest, backupDir + name, true);
                LogService.Log("Renamed " + dest + " to " + backupDir + name);
            }
            File.Move(file, dest);
            LogService.Log("Renamed " + file + " to " + dest);
        }
    }

    // ---------- 进程辅助 ----------

    public static (int exitCode, string output) RunProcessCaptured(string fileName, string arguments)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var proc = Process.Start(psi);
            if (proc == null) return (-1, "");
            var stdout = proc.StandardOutput.ReadToEnd();
            var stderr = proc.StandardError.ReadToEnd();
            proc.WaitForExit();
            return (proc.ExitCode, stdout + stderr);
        }
        catch (Exception exc)
        {
            LogService.Log("Failed to run " + fileName + " " + arguments + ": " + exc, LogLevel.Exception);
            return (-1, exc.Message);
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

    // ---------- 删除到回收站 ----------

    public static void MoveToTrash(string path)
    {
        if (path == "" || !Directory.Exists(path) && !File.Exists(path)) return;
        try
        {
            if (OperatingSystem.IsWindows())
            {
                try
                {
                    if (Directory.Exists(path))
                        Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(path,
                            Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                            Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                    else
                        Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path,
                            Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                            Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                    return;
                }
                catch
                {
                    // 回退到直接删除
                }
                if (Directory.Exists(path)) Directory.Delete(path, true);
                else File.Delete(path);
            }
            else if (OperatingSystem.IsMacOS())
            {
                var trashDir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "/.Trash";
                var target = Path.Combine(trashDir, Path.GetFileName(path.TrimEnd('/')));
                if (Directory.Exists(path)) Directory.Move(path, target);
                else File.Move(path, target);
            }
            else
            {
                // Linux: 尝试 gio trash，失败则直接删除
                var psi = new ProcessStartInfo("gio", "trash \"" + path + "\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                using var proc = Process.Start(psi);
                proc?.WaitForExit(5000);
                if (proc == null || proc.ExitCode != 0)
                {
                    if (Directory.Exists(path)) Directory.Delete(path, true);
                    else if (File.Exists(path)) File.Delete(path);
                }
            }
        }
        catch (Exception exc)
        {
            LogService.Log("MoveToTrash failed for " + path + ": " + exc, LogLevel.Exception);
            try
            {
                if (Directory.Exists(path)) Directory.Delete(path, true);
                else if (File.Exists(path)) File.Delete(path);
            }
            catch { }
        }
    }

    static async Task WaitUntilGone(string path)
    {
        var deadline = DateTime.Now.AddSeconds(30);
        while ((Directory.Exists(path) || File.Exists(path)) && DateTime.Now < deadline)
        {
            await Task.Delay(100);
        }
    }

    // ---------- 拖拽补丁 ----------

    /// <summary>把拖入的补丁文件复制到安装器目录，返回是否有文件被复制。</summary>
    public static bool DragPatch(string[] paths)
    {
        bool copied = false;
        foreach (var path in paths)
        {
            if (Directory.Exists(path))
            {
                copied |= DragPatch(Directory.GetFiles(path));
                continue;
            }
            if (File.Exists(path))
            {
                var file = Path.GetFileName(path.Trim('"'));
                try
                {
                    File.Copy(path, Path.Combine(AppPaths.BaseDir, file), true);
                    LogService.Log("Copied " + path + " to " + AppPaths.GetGameDirPath(file));
                    copied = true;
                }
                catch (Exception exc)
                {
                    LogService.Log("Error happened when copying " + path + " to " + AppPaths.GetGameDirPath(file) + ": " + exc, LogLevel.Exception);
                }
            }
        }
        return copied;
    }
}
