using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DeltaruneChinesePatcherAvalonia.Services;

namespace DeltaruneChinesePatcherAvalonia.ViewModels;

/// <summary>请求显示补丁选择窗口（使用备份 / 直接安装）。</summary>
public class PatchChoiceRequest
{
    public required string ContentKey { get; init; }
    public string? Version { get; init; }
    public required bool UseBackup { get; init; }
}

/// <summary>请求显示结果弹窗。</summary>
public class PopupRequest
{
    public required string Title { get; init; }
    public required string Content { get; init; }
    public bool ShowLog { get; init; }
    /// <summary>弹窗尺寸（对应 Godot popup_size，null 用默认）。</summary>
    public (double Width, double Height)? Size { get; init; }
}

public partial class MainViewModel : ViewModelBase
{
    readonly PatcherService _patcher = new();

    public ObservableCollection<string> Languages { get; } = new(LocalizationManager.AvailableLocales
        .Select(LocalizationManager.GetLanguageDisplayName));

    // ---------- UI 事件（由 View 订阅） ----------
    public event Action? RequestBrowse;
    public event Action<PatchChoiceRequest>? RequestPatchChoice;
    public event Action<PopupRequest>? RequestShowPopup;
    public event Action<string>? RequestShowReadme;
    public event Action? RequestShowTutorial;
    public event Action<AdvancedViewModel>? RequestShowAdvanced;
    public event Action? RequestShowPopup1225;

    // ---------- 可观察属性 ----------

    [ObservableProperty]
    public partial string GamePath { get; set; } = "";

    [ObservableProperty]
    public partial string PathValidText { get; set; } = "";

    [ObservableProperty]
    public partial string PathValidForeground { get; set; } = "#FF0000";

    [ObservableProperty]
    public partial string PatchVersionText { get; set; } = "";

    [ObservableProperty]
    public partial string PatcherVersionText { get; set; } = "";

    [ObservableProperty]
    public partial string InfoTooltip { get; set; } = "locInfo";

    [ObservableProperty]
    public partial bool UpdatePatchRowVisible { get; set; }

    [ObservableProperty]
    public partial bool ProgressVisible { get; set; }

    [ObservableProperty]
    public partial double ProgressMax { get; set; } = 1;

    [ObservableProperty]
    public partial double ProgressValue { get; set; }

    [ObservableProperty]
    public partial string ProgressText { get; set; } = "";

    [ObservableProperty]
    public partial bool PatchEnabled { get; set; }

    [ObservableProperty]
    public partial bool UnpatchEnabled { get; set; }

    [ObservableProperty]
    public partial bool InputEnabled { get; set; } = true;

    /// <summary>语言按钮是否可用：初始化期间禁用（对应 Godot nodeComboLanguage.Disabled）。</summary>
    [ObservableProperty]
    public partial bool LanguageEnabled { get; set; } = false;

    [ObservableProperty]
    public partial bool UpdatePatcherVisible { get; set; }

    [ObservableProperty]
    public partial string UpdatePatcherText { get; set; } = "";

    [ObservableProperty]
    public partial bool RunWithoutSteamEnabled { get; set; }

    [ObservableProperty]
    public partial int SelectedLanguageIndex { get; set; } = -1;

    /// <summary>当前语言显示名（语言按钮文本）。</summary>
    public string LanguageDisplayName => LocalizationManager.GetLanguageDisplayName(LocalizationManager.Locale);

    public string GamePathTooltip => LocalizationManager.Translate("locDeltaruneDir");
    public string RunGameTooltip => LocalizationManager.Translate("locRungameTooltip");
    public string UpdatePatcherTooltip => LocalizationManager.Translate("locClickToUpdate");

    public string BrowseText => LocalizationManager.Translate("locBrowse");
    public string PatchText => LocalizationManager.Translate("locPatch");
    public string UnpatchText => LocalizationManager.Translate("locUnpatch");
    public string UpdatePatchText => LocalizationManager.Translate("locUpdatePatch");
    public string RunGameText => LocalizationManager.Translate("locRungame");
    public string AdvancedTooltip => LocalizationManager.Translate("locAdvancedTooltip");
    public string UpdatePatchTooltip => LocalizationManager.Translate("locUpdatePatchInfo"
        + (GamePathFinder.OsName == "macOS" ? "Mac" : ""));

    /// <summary>更新补丁按钮文本：平时为 locUpdatePatch，下载时显示进度（对应 Godot nodeBtnUpdatePatch.Text）。</summary>
    [ObservableProperty]
    public partial string UpdatePatchButtonText { get; set; } = "";

    /// <summary>更新补丁按钮是否可用（下载中禁用，对应 Godot nodeBtnUpdatePatch.Disabled）。</summary>
    [ObservableProperty]
    public partial bool UpdatePatchEnabled { get; set; } = true;

    bool _inited = false;
    bool _initStarted = false;
    bool _firstRun = true;
    bool _readmeShown = false;
    bool _downloading = false;
    JsonElement? _patchReleases;
    JsonElement? _patcherReleases;

    public MainViewModel()
    {
        _patcher.PatchFinished += OnPatchFinished;
        LocalizationManager.LocaleChanged += OnLocaleChanged;
        SelectedLanguageIndex = Math.Max(0, LocalizationManager.AvailableLocales
            .ToList().IndexOf(LocalizationManager.Locale));
        UpdatePatchButtonText = UpdatePatchText;
    }

    void OnLocaleChanged()
    {
        // 语言切换后刷新全部文本
        SelectedLanguageIndex = Math.Max(0, LocalizationManager.AvailableLocales
            .ToList().IndexOf(LocalizationManager.Locale));
        OnPropertyChanged(nameof(LanguageDisplayName));
        RefreshStaticTexts();
    }

    /// <summary>切换到指定语言（语言菜单项回调）。</summary>
    public void ChangeLanguage(string locale)
    {
        if (locale == LocalizationManager.Locale) return;
        LocalizationManager.Locale = locale;
        _ = ReInitAsync();
    }

    void RefreshStaticTexts()
    {
        OnPropertyChanged(nameof(GamePathTooltip));
        OnPropertyChanged(nameof(RunGameTooltip));
        OnPropertyChanged(nameof(BrowseText));
        OnPropertyChanged(nameof(PatchText));
        OnPropertyChanged(nameof(UnpatchText));
        OnPropertyChanged(nameof(UpdatePatchText));
        OnPropertyChanged(nameof(RunGameText));
        OnPropertyChanged(nameof(AdvancedTooltip));
        OnPropertyChanged(nameof(UpdatePatchTooltip));
        OnPropertyChanged(nameof(UpdatePatcherTooltip));
        if (!_downloading)
        {
            UpdatePatchButtonText = UpdatePatchText;
        }
        // 语言切换后重新渲染路径校验文本（其翻译依赖当前语言）
        if (!string.IsNullOrEmpty(GamePath))
        {
            var result = _patcher.PathCheck(PatcherService.PathTrim(GamePath));
            UpdatePathButtons(result);
        }
        else
        {
            PathValidText = StripBbcode(LocalizationManager.Translate("locPatchInvalidExists"));
            PathValidForeground = "#FF0000";
        }
    }

    partial void OnSelectedLanguageIndexChanged(int value)
    {
        if (value < 0 || value >= LocalizationManager.AvailableLocales.Count) return;
        var locale = LocalizationManager.AvailableLocales[value];
        if (locale == LocalizationManager.Locale) return;
        LocalizationManager.Locale = locale;
        _ = ReInitAsync();
    }

    // ---------- 初始化 ----------

    /// <summary>完整重新初始化（对应 Godot 版 _Ready）。</summary>
    public async Task ReInitAsync()
    {
        _inited = false;
        _initStarted = false;
        LanguageEnabled = false; // 初始化期间禁用语言按钮（对应 Godot nodeComboLanguage.Disabled）
        LogService.Log("Re-initializing...");
        await InitAsync();
    }

    public async Task InitAsync()
    {
        if (_initStarted) return;
        _initStarted = true;
        try
        {
            if (!_inited)
            {
                AppPaths.DetectPatchFiles();
                PatchEnabled = AppPaths.PatchVer != "locNotFound";
            }

            // 安装器版本号
            var datedict = DateTime.Now;
            var is1225 = datedict.Month == 12 && datedict.Day == 25;
            var ver = GitHubApi.PatcherVersion;
            if (AppPaths.PatchVer == "1225" || AppPaths.PatchVer == "■■■■" || is1225)
            {
                PatcherVersionText = "v1225";
                InfoTooltip = "locAdvancedTooltip";
            }
            else
            {
                PatcherVersionText = "v" + ver
                    + (AppPaths.IsSelfExtract ? "-SelfExtract" : "")
#if DEBUG
                    + "-DebugBuild";
#else
                    ;
#endif
            }

            // 语言选项
            if (!_inited)
            {
                SelectedLanguageIndex = Math.Max(0, LocalizationManager.AvailableLocales
                    .ToList().IndexOf(LocalizationManager.Locale));
            }

            // 读取之前的游戏路径
            var gamePath = AppPaths.ReadSavedGamePath();
            if (gamePath == "" && !_inited)
            {
                gamePath = GamePathFinder.FindGamePath();
            }
            GamePath = gamePath;

            if (gamePath == "" && !_inited)
            {
                RequestBrowse?.Invoke();
            }

            // 版本文本初始化
            PatchVersionText = LocalizationManager.Translate("locLocalVer") + "\n"
                + LocalizationManager.Translate("locFullVersion") + " [" + LocalizationManager.Translate(AppPaths.PatchVer) + "]"
                + (!string.IsNullOrEmpty(AppPaths.DemoPatchVer)
                    ? "  |  " + LocalizationManager.Translate("locDemoVersion") + " [" + AppPaths.DemoPatchVer + "]"
                    : "")
                + "\n" + LocalizationManager.Translate("locLatestVer") + LocalizationManager.Translate("locRequesting");
            UpdatePatchRowVisible = false;

            // 自动显示 readme（每次初始化都会重新检查，对应 Godot 版 _Ready 行为）
            var readmeFile = AppPaths.FindReadmeFile();
            if (readmeFile != null)
            {
                try
                {
                    var text = System.IO.File.ReadAllText(readmeFile);
                    _readmeShown = true;
                    RequestShowReadme?.Invoke(text);
                }
                catch (Exception exc)
                {
                    LogService.Log("Failed to read readme: " + exc, LogLevel.Exception);
                }
            }

            // 首次启动：显示使用须知 + macOS 隔离检测
            if (_firstRun)
            {
                _firstRun = false;

                // 每次启动显示使用须知（对应 Godot 版 Tutorial 窗口）
                RequestShowTutorial?.Invoke();

                // macOS 隔离检测
                if (OperatingSystem.IsMacOS())
                {
                    var execPath = Environment.ProcessPath ?? "";
                    var hasAppTranslocation = MacQuarantine.HasAppTranslocation(execPath);
                    LogService.Log("macOS AppTranslocation: " + (hasAppTranslocation ? "Detected (" + execPath + ")" : "Not detected"));
                    if (hasAppTranslocation)
                    {
                        var (detected, app, date) = MacQuarantine.CheckQuarantine(execPath);
                        var quarantineInfo = detected && app != ""
                            ? LocalizationManager.Translate("locMacQuarantineXattrInfo").Replace("{0}", app).Replace("{1}", date)
                            : "";
                        RequestShowPopup?.Invoke(new PopupRequest
                        {
                            Title = LocalizationManager.Translate("locMacQuarantineTitle"),
                            Content = LocalizationManager.Translate("locMacQuarantineFound").Replace("{0}", quarantineInfo),
                        });
                    }
                }
            }

            // 贡献者
            var contributors = await GitHubApi.GetContributorsAsync();
            if (contributors != "")
            {
                InfoTooltip = LocalizationManager.Translate("locInfoContributors")
                    .Replace("{CONTRIBUTORS}", contributors);
            }

            // 补丁版本号
            try
            {
                if (!_inited)
                {
                    _patchReleases = await GitHubApi.GetPatchLatestAsync();
                }
                if (_patchReleases == null) throw new InvalidOperationException("no release data");

                var latestver = _patchReleases.Value.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";
                if (latestver == "1225" && is1225) latestver = "■■■■";

                PatchVersionText = LocalizationManager.Translate("locLocalVer") + "\n"
                    + LocalizationManager.Translate("locFullVersion") + " [" + LocalizationManager.Translate(AppPaths.PatchVer) + "]";
                if (!string.IsNullOrEmpty(AppPaths.DemoPatchVer))
                {
                    PatchVersionText += "  |  " + LocalizationManager.Translate("locDemoVersion") + " [" + AppPaths.DemoPatchVer + "]";
                }
                PatchVersionText += "\n" + LocalizationManager.Translate("locLatestVer") + latestver;

                var tag = _patchReleases.Value.TryGetProperty("tag_name", out var tg) ? tg.GetString() : "";
                if (AppPaths.PatchVer != tag || AppPaths.DemoPatchVer != tag)
                {
                    PatchVersionText += LocalizationManager.Translate("locUpdateAvailable");
                    if (!AppPaths.IsSelfExtract)
                    {
                        UpdatePatchRowVisible = true;
                    }
                }
                UpdatePathText(GamePath, false);

                // 若已显示 readme，则从补丁 Release 拉取最新 readme 并更新
                if (_readmeShown && _patchReleases.Value.TryGetProperty("assets", out var assets)
                    && assets.ValueKind == JsonValueKind.Array)
                {
                    foreach (var asset in assets.EnumerateArray())
                    {
                        var assetName = asset.TryGetProperty("name", out var an) ? (an.GetString() ?? "").ToLower() : "";
                        if (!assetName.Contains("readme", StringComparison.Ordinal)) continue;
                        var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                        if (url == null) continue;
                        try
                        {
                            using var http = new System.Net.Http.HttpClient();
                            http.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0");
                            var text = await http.GetStringAsync(url);
                            System.IO.File.WriteAllText(AppPaths.GetGameDirPath("readme.txt"), text);
                            RequestShowReadme?.Invoke(text);
                        }
                        catch (Exception exc)
                        {
                            LogService.Log("Failed to download readme: " + exc, LogLevel.Exception);
                        }
                        break;
                    }
                }
            }
            catch (Exception exc)
            {
                LogService.Log("Exception catched when requesting patch latest: " + exc, LogLevel.Exception);
            }

            // 安装器更新
            if (!_inited && !AppPaths.IsSelfExtract)
            {
                try
                {
                    _patcherReleases = await GitHubApi.GetPatcherLatestAsync();
                    var patcherTag = _patcherReleases != null &&
                        _patcherReleases.Value.TryGetProperty("tag_name", out var pt) ? pt.GetString() : "";
                    if (!string.IsNullOrEmpty(patcherTag) && patcherTag != "v" + GitHubApi.PatcherVersion)
                    {
                        UpdatePatcherText = LocalizationManager.Translate("locUpdate").Replace("{VER}", patcherTag);
                        UpdatePatcherVisible = true;
                    }
                }
                catch (Exception exc)
                {
                    LogService.Log("Exception catched when requesting patcher latest: " + exc, LogLevel.Exception);
                }
            }

            _inited = true;
            LanguageEnabled = true;
            UpdatePatchEnabled = true;
            UpdatePatchButtonText = UpdatePatchText; // 初始化完成后重置下载按钮文本（对应 Godot _Ready 重置）
        }
        catch (Exception exc)
        {
            LogService.Log("Init exception: " + exc, LogLevel.Exception);
            LanguageEnabled = true;
        }
    }

    // ---------- 路径 ----------
    partial void OnGamePathChanged(string value)
    {
        var trimmed = PatcherService.PathTrim(value);
        if (trimmed != value) GamePath = trimmed;
        var result = _patcher.PathCheck(trimmed);
        UpdatePathButtons(result);
    }

    void UpdatePathButtons(PathCheckResult result)
    {
        if (result.Status == PathCheckStatus.ValidFull || result.Status == PathCheckStatus.ValidDemo)
        {
            PathValidText = StripBbcode(LocalizationManager.Translate(result.Status == PathCheckStatus.ValidFull ? "locPatchValidFull" : "locPatchValidDemo"));
            PathValidForeground = "#00FF00";
        }
        else
        {
            PathValidText = StripBbcode(LocalizationManager.Translate(StatusToKey(result.Status)));
            PathValidForeground = "#FF0000";
        }

        PatchEnabled = result.Exists
            && !(AppPaths.PatchVer == "locNotFound" && !result.IsDemo)
            && !(string.IsNullOrEmpty(AppPaths.DemoPatchVer) && result.IsDemo);
        UnpatchEnabled = result.Exists;
        RunWithoutSteamEnabled = result.Exists && (GamePathFinder.OsName is "Windows" or "macOS");
    }

    /// <summary>移除 Godot RichTextLabel 的 bbcode 标记（[color=xxx]...[/color]），Avalonia 直接绑定颜色。</summary>
    static string StripBbcode(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        // 去掉 [color=red]、[/color] 等所有 bbcode 标签并清理首尾空白
        var result = System.Text.RegularExpressions.Regex.Replace(text, @"\[/?[a-zA-Z0-9_=#]+\]", "");
        return result.Trim();
    }

    static string StatusToKey(PathCheckStatus status) => status switch
    {
        PathCheckStatus.InvalidFile => "locPatchInvalidFile",
        PathCheckStatus.InvalidExists => "locPatchInvalidExists",
        PathCheckStatus.InvalidSame => "locPatchInvalidSame",
        PathCheckStatus.InvalidUT => "locPatchInvalidUT",
        _ => "locPatchInvalid",
    };

    /// <summary>更新版本文本中的“已安装补丁版本”。</summary>
    public void UpdatePathText(string gamePath, bool trimming = true)
    {
        try
        {
            if (gamePath != "" && System.IO.File.Exists(gamePath + "/backup/version"))
            {
                var vertxt = System.IO.File.ReadAllText(gamePath + "/backup/version").Trim();
                var now = DateTime.Now;
                if (vertxt == "1225" && now.Month == 12 && now.Day == 25)
                {
                    vertxt = "■■■■";
                }
                PatchVersionText = (trimming
                        ? PatchVersionText.Substring(0, PatchVersionText.LastIndexOf('\n'))
                        : PatchVersionText)
                    + "\n" + LocalizationManager.Translate("locInstalledVer") + vertxt;
            }
        }
        catch (Exception exc)
        {
            LogService.Log("UpdatePathText exception: " + exc, LogLevel.Exception);
        }
    }

    // ---------- 命令 ----------

    [RelayCommand]
    public void Browse() => RequestBrowse?.Invoke();

    /// <summary>文件夹选择回调（View 调用）。</summary>
    public void OnDirectorySelected(string dir)
    {
        GamePath = dir;
        AppPaths.SaveGamePath(dir);
    }

    [RelayCommand]
    public async Task PatchAsync()
    {
        InputEnabled = false;
        PatchEnabled = false;
        UnpatchEnabled = false;
        _patcher.BeginSession();
        TaskbarProgress.SetProgressState(TaskbarProgressState.Indeterminate);

        var path = PatcherService.PathTrim(GamePath);
        GamePath = path;
        var result = _patcher.PathCheck(path, true);
        if (!result.Exists)
        {
            InputEnabled = true;
            return;
        }

        // 检测到备份：询问使用备份还是直接安装
        if (System.IO.Directory.Exists(path + "/backup") && !result.OnlyFoundBackup)
        {
            string contentKey;
            string? version = null;
            if (System.IO.File.Exists(path + "/backup/version"))
            {
                version = System.IO.File.ReadAllText(path + "/backup/version").Trim();
                contentKey = "locBakVerDetected";
            }
            else
            {
                contentKey = "locBakDetected";
            }
            RequestPatchChoice?.Invoke(new PatchChoiceRequest
            {
                ContentKey = contentKey,
                Version = version,
                UseBackup = true,
            });
            return;
        }

        await _patcher.Patch(path, result.OnlyFoundBackup);
    }

    /// <summary>补丁选择窗口被关闭（未选择）时恢复输入。</summary>
    public void ReenableInput()
    {
        InputEnabled = true;
        OnGamePathChanged(GamePath);
    }

    /// <summary>补丁选择窗口的回调：使用备份恢复后安装。</summary>
    public async Task PatchWithBackupAsync()
    {
        var path = PatcherService.PathTrim(GamePath);
        await _patcher.Patch(path, true);
    }

    /// <summary>补丁选择窗口的回调：直接安装。</summary>
    public async Task PatchDirectlyAsync()
    {
        var path = PatcherService.PathTrim(GamePath);
        await _patcher.Patch(path, false);
    }

    [RelayCommand]
    public async Task UnpatchAsync()
    {
        InputEnabled = false;
        PatchEnabled = false;
        UnpatchEnabled = false;
        TaskbarProgress.SetProgressState(TaskbarProgressState.Indeterminate);

        var path = PatcherService.PathTrim(GamePath);
        var (success, infoKey) = await _patcher.Unpatch(path);
        RequestShowPopup?.Invoke(new PopupRequest
        {
            Title = LocalizationManager.Translate("locResult"),
            Content = LocalizationManager.Translate(infoKey),
        });
        OnGamePathChanged(GamePath);
        InputEnabled = true;
    }

    [RelayCommand]
    public void Info()
    {
        OpenUrl("https://github.com/SheepYhangCN/DeltaruneChinesePatcherAvalonia");
    }

    /// <summary>运行游戏菜单选择：1=完整版Steam 2=Demo Steam 3=免Steam。</summary>
    public void RunGame(int selected)
    {
        switch (selected)
        {
            case 1:
                OpenUrl("steam://run/1671210");
                break;
            case 2:
                OpenUrl("steam://run/1690940");
                break;
            case 3:
                var path = PatcherService.PathTrim(GamePath);
                if (GamePathFinder.OsName == "Windows")
                {
                    try
                    {
                        var psi = new ProcessStartInfo
                        {
                            FileName = path + "/DELTARUNE.exe",
                            WorkingDirectory = path,
                            UseShellExecute = false,
                        };
                        Process.Start(psi);
                    }
                    catch (Exception exc)
                    {
                        LogService.Log("Failed to launch game: " + exc, LogLevel.Exception);
                    }
                }
                else if (GamePathFinder.OsName == "macOS")
                {
                    try
                    {
                        var appBundlePath = System.IO.Path.GetFullPath(path + "/../..");
                        Process.Start("/usr/bin/open", "-a \"" + appBundlePath + "\"");
                    }
                    catch (Exception exc)
                    {
                        LogService.Log("Failed to launch game: " + exc, LogLevel.Exception);
                    }
                }
                break;
        }
    }

    /// <summary>更新补丁菜单选择：1/2=完整版自动/浏览器，4/5=Demo自动/浏览器。</summary>
    public async Task UpdatePatchSelectedAsync(int selected)
    {
        if (_patchReleases == null) return;
        switch (selected)
        {
            case 1:
                await DownloadPatchAsync(false);
                break;
            case 2:
                OpenPatchBrowser(false);
                break;
            case 4:
                await DownloadPatchAsync(true);
                break;
            case 5:
                OpenPatchBrowser(true);
                break;
        }
    }

    public async Task DownloadPatchAsync(bool demo)
    {
        if (_patchReleases == null) return;
        _downloading = true;
        UpdatePatchEnabled = false; // 下载中禁用按钮（对应 Godot nodeBtnUpdatePatch.Disabled = true）
        ProgressVisible = true;
        ProgressValue = 0;
        ProgressMax = 1;
        ProgressText = "";
        TaskbarProgress.SetProgressState(TaskbarProgressState.Normal);
        TaskbarProgress.SetProgressValue(0, 1);

        var (fileName, size, success) = await GitHubApi.DownloadPatchAsync(_patchReleases.Value, demo,
            (total, max) =>
            {
                if (max > 0)
                {
                    ProgressMax = max;
                    ProgressValue = total;
                    TaskbarProgress.SetProgressValue(total, max);
                }
                // 进度显示到按钮文本（对应 Godot nodeBtnUpdatePatch.Text）
                UpdatePatchButtonText = FormatMiB(total) + " / " + FormatMiB(max) + " MiB";
            });

        ProgressVisible = false;
        if (!success)
        {
            _downloading = false;
            UpdatePatchEnabled = true; // 失败后恢复按钮
            TaskbarProgress.SetProgressState(TaskbarProgressState.Error);
            UpdatePatchButtonText = LocalizationManager.Translate("locDownloadFailed") + "HTTP";
            RequestShowPopup?.Invoke(new PopupRequest
            {
                Title = LocalizationManager.Translate("locResult"),
                Content = LocalizationManager.Translate("locDownloadFailed") + "HTTP",
            });
            UpdatePatchRowVisible = true;
            return;
        }

        // 删除旧 patch
        foreach (var file in System.IO.Directory.GetFiles(AppPaths.BaseDir))
        {
            var name = System.IO.Path.GetFileName(file);
            if (name.StartsWith("patch_", StringComparison.Ordinal)
                && ((demo && name.Contains("demo", StringComparison.OrdinalIgnoreCase))
                    || (!demo && !name.Contains("demo", StringComparison.OrdinalIgnoreCase))))
            {
                try
                {
                    System.IO.File.Delete(file);
                    LogService.Log("Removed " + file);
                }
                catch (Exception exc)
                {
                    LogService.Log("Failed to remove " + file + ": " + exc, LogLevel.Exception);
                }
            }
        }

        // 重命名临时文件
        var tempFile = AppPaths.GetGameDirPath("_downloadingtemp_" + fileName);
        var finalFile = AppPaths.GetGameDirPath(fileName);
        try
        {
            System.IO.File.Move(tempFile, finalFile, true);
            LogService.Log($"Renamed {tempFile} to {finalFile}.");
        }
        catch (Exception exc)
        {
            LogService.Log("Failed to rename downloaded file: " + exc, LogLevel.Exception);
        }

        // 5 秒后重启初始化
        TaskbarProgress.SetProgressState(TaskbarProgressState.NoProgress);
        UpdatePatchButtonText = LocalizationManager.Translate("locRestartIn5Sec");
        ProgressVisible = true;
        ProgressMax = 1;
        ProgressValue = 0;
        await Task.Delay(5000);
        ProgressVisible = false;
        _downloading = false;
        await ReInitAsync();
    }

    public void OpenPatchBrowser(bool demo)
    {
        if (_patchReleases == null) return;
        // 删除旧 patch
        foreach (var file in System.IO.Directory.GetFiles(AppPaths.BaseDir))
        {
            var name = System.IO.Path.GetFileName(file);
            if (name.StartsWith("patch_", StringComparison.Ordinal)
                && ((demo && name.Contains("demo", StringComparison.OrdinalIgnoreCase))
                    || (!demo && !name.Contains("demo", StringComparison.OrdinalIgnoreCase))))
            {
                try
                {
                    System.IO.File.Delete(file);
                    LogService.Log("Removed " + file);
                }
                catch (Exception exc)
                {
                    LogService.Log("Failed to remove " + file + ": " + exc, LogLevel.Exception);
                }
            }
        }

        if (_patchReleases.Value.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            var os = GamePathFinder.OsName.ToLower();
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var n) ? (n.GetString() ?? "").ToLower() : "";
                if (!name.Contains(os, StringComparison.Ordinal)) continue;
                if (demo != name.Contains("demo", StringComparison.Ordinal)) continue;
                var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                if (url != null)
                {
                    OpenUrl(url);
                    break;
                }
            }
        }
    }

    [RelayCommand]
    public void UpdatePatcher()
    {
        if (_patcherReleases == null) return;
        if (_patcherReleases.Value.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            var os = GamePathFinder.OsName.ToLower();
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var n) ? (n.GetString() ?? "").ToLower() : "";
                if (!name.Contains(os, StringComparison.Ordinal)) continue;
                var url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                if (url != null)
                {
                    OpenUrl(url);
                    break;
                }
            }
        }
    }

    [RelayCommand]
    public void OpenAdvanced()
    {
        var vm = new AdvancedViewModel(_patcher);
        vm.PathDetected += path =>
        {
            GamePath = path;
            OnGamePathChanged(path);
        };
        RequestShowAdvanced?.Invoke(vm);
    }

    public void OpenTutorialVideo() => OpenUrl("https://www.bilibili.com/video/BV1AuZcBJE56");

    // ---------- 补丁结果处理 ----------

    async void OnPatchFinished(PatchFinishResult result)
    {
        try
        {
            var path = PatcherService.PathTrim(GamePath);
            // 清理 xdelta 文件
            _patcher.CleanupXDeltaFiles(path);

            var content = LocalizationManager.Translate(result.InfoKey)
                .Replace("{USEDTIME}", result.UsedTime);

            if (result.Success)
            {
                AppPaths.SaveGamePath(path);
                TaskbarProgress.SetProgressState(TaskbarProgressState.NoProgress);
                // 写日志
                WriteLogFile();
                RequestShowPopup?.Invoke(new PopupRequest
                {
                    Title = LocalizationManager.Translate("locResult"),
                    Content = content,
                    ShowLog = result.ShowLog,
                    Size = result.PopupSize,
                });
            }
            else
            {
                TaskbarProgress.SetProgressState(TaskbarProgressState.Error);
                if (!_patcher.BypassRestoreWhenFailed)
                {
                    LogService.Log("Restoring backup...");
                    await PatcherService.RestoreData(path);
                }
                else
                {
                    LogService.Log("Restoring backup bypassed.");
                }
                WriteLogFile();
                RequestShowPopup?.Invoke(new PopupRequest
                {
                    Title = LocalizationManager.Translate("locResult"),
                    Content = content,
                    ShowLog = result.ShowLog,
                    Size = result.PopupSize,
                });
            }

            // 1225 check
            var now = DateTime.Now;
            if (now.Month == 12 && now.Day == 25)
            {
                RequestShowPopup1225?.Invoke();
            }

            InputEnabled = true;
            OnGamePathChanged(GamePath);
        }
        catch (Exception exc)
        {
            LogService.Log("OnPatchFinished exception: " + exc, LogLevel.Exception);
            InputEnabled = true;
        }
    }

    public void WriteLogFile()
    {
        try
        {
            System.IO.File.WriteAllText(AppPaths.GetGameDirPath("log.txt"), LogService.GetLogText());
        }
        catch (Exception exc)
        {
            LogService.Log("Failed to write log.txt: " + exc, LogLevel.Exception);
        }
    }

    // ---------- 拖拽 ----------

    public bool DragPatchFiles(string[] paths)
    {
        var copied = PatcherService.DragPatch(paths);
        if (copied)
        {
            _ = ReInitAsync();
        }
        return copied;
    }

    // ---------- 工具 ----------

    static string FormatMiB(double bytes) => Math.Round(bytes / 1024d / 1024d, 2).ToString("0.00");

    public static void OpenUrl(string url)
    {
        try
        {
            var psi = new ProcessStartInfo(url)
            {
                UseShellExecute = true,
            };
            Process.Start(psi);
        }
        catch (Exception exc)
        {
            LogService.Log("Failed to open " + url + ": " + exc, LogLevel.Exception);
        }
    }
}
