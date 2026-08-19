using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DeltaruneChinesePatcherAvalonia.Services;

namespace DeltaruneChinesePatcherAvalonia.ViewModels;

/// <summary>
/// 高级选项窗口 ViewModel：对应 Godot 版 Advanced 窗口的全部选项。
/// </summary>
public partial class AdvancedViewModel : ViewModelBase
{
    readonly PatcherService _patcher;

    public AdvancedViewModel(PatcherService patcher)
    {
        _patcher = patcher;

        BypassHash = patcher.BypassHash;
        BypassTooLong = patcher.BypassTooLong;
        BypassSamePath = patcher.BypassSamePath;
        UseInstalledXDelta = ExternalTools.UseInstalledXDelta;
        UseInstalled7Zip = ExternalTools.UseInstalled7Zip;
        BypassRestoreWhenFailed = patcher.BypassRestoreWhenFailed;
        ForcePatchIndex = patcher.ForcePatch;
        XDeltaOverride = ExternalTools.XDeltaOverride;
        SevenZipOverride = ExternalTools.SevenZipOverride;
        OverrideOS = GamePathFinder.OsName;
        GitHubApiSource = GitHubApi.ApiBase;
    }

    [ObservableProperty]
    public partial bool BypassHash { get; set; }

    [ObservableProperty]
    public partial bool BypassTooLong { get; set; }

    [ObservableProperty]
    public partial bool BypassSamePath { get; set; }

    [ObservableProperty]
    public partial bool UseInstalledXDelta { get; set; }

    [ObservableProperty]
    public partial bool UseInstalled7Zip { get; set; }

    [ObservableProperty]
    public partial bool BypassRestoreWhenFailed { get; set; }

    [ObservableProperty]
    public partial int ForcePatchIndex { get; set; }

    [ObservableProperty]
    public partial string XDeltaOverride { get; set; }

    [ObservableProperty]
    public partial string SevenZipOverride { get; set; }

    [ObservableProperty]
    public partial string OverrideOS { get; set; }

    [ObservableProperty]
    public partial string GitHubApiSource { get; set; }

    /// <summary>窗口缩放覆盖（对应 Godot OverrideScale SpinBox）。</summary>
    [ObservableProperty]
    public partial double OverrideScaleValue { get; set; } = WindowScale.Scale;

    // ---------- 本地化文本 ----------

    public string Title => LocalizationManager.Translate("locAdvanced");
    public string TriggerPathText => LocalizationManager.Translate("locTriggerPathDetect");
    public string BypassHashText => LocalizationManager.Translate("locBypassHash");
    public string BypassTooLongText => LocalizationManager.Translate("locBypassTooLong");
    public string BypassSamePathText => LocalizationManager.Translate("locBypassSamePath");
    public string UseInstalledXDeltaText => LocalizationManager.Translate("locUseInstalledXDelta");
    public string UseInstalled7ZipText => LocalizationManager.Translate("locUseInstalled7Zip");
    public string BypassRestoreText => LocalizationManager.Translate("locBypassRestoreWhenFailed");
    public string ForcePatchTypeText => LocalizationManager.Translate("locForcePatchType");
    public string XDeltaPathText => LocalizationManager.Translate("locXDeltaPath");
    public string SevenZipPathText => LocalizationManager.Translate("loc7zipPath");
    public string OverrideOSText => LocalizationManager.Translate("locOverrideOS");
    public string GithubApiSourceText => LocalizationManager.Translate("locGithubApiSource");
    public string OverrideScaleText => LocalizationManager.Translate("locOverrideScale");
    public string EmptyToDisableText => LocalizationManager.Translate("locEmptyToDisable");
    public string RuntimeOsPlaceholder { get; private set; } = "";

    public IReadOnlyList<string> ForcePatchOptions { get; } =
    [
        LocalizationManager.Translate("locDisabled"),
        LocalizationManager.Translate("locFullVersion"),
        LocalizationManager.Translate("locDemoVersion"),
    ];

    /// <summary>当前强制补丁类型显示名（按钮文本）。</summary>
    public string ForcePatchDisplayName
    {
        get
        {
            var idx = Math.Clamp(ForcePatchIndex, 0, ForcePatchOptions.Count - 1);
            return ForcePatchOptions[idx];
        }
    }

    /// <summary>选择强制补丁类型（菜单项回调）。</summary>
    public void SelectForcePatch(int index)
    {
        ForcePatchIndex = index;
        OnPropertyChanged(nameof(ForcePatchDisplayName));
    }

    public void RefreshLocalizedTexts()
    {
        RuntimeOsPlaceholder = OperatingSystem.IsWindows() ? "Windows" : OperatingSystem.IsMacOS() ? "macOS" : "Linux";
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(TriggerPathText));
        OnPropertyChanged(nameof(BypassHashText));
        OnPropertyChanged(nameof(BypassTooLongText));
        OnPropertyChanged(nameof(BypassSamePathText));
        OnPropertyChanged(nameof(UseInstalledXDeltaText));
        OnPropertyChanged(nameof(UseInstalled7ZipText));
        OnPropertyChanged(nameof(BypassRestoreText));
        OnPropertyChanged(nameof(ForcePatchTypeText));
        OnPropertyChanged(nameof(XDeltaPathText));
        OnPropertyChanged(nameof(SevenZipPathText));
        OnPropertyChanged(nameof(OverrideOSText));
        OnPropertyChanged(nameof(GithubApiSourceText));
        OnPropertyChanged(nameof(OverrideScaleText));
        OnPropertyChanged(nameof(EmptyToDisableText));
        OnPropertyChanged(nameof(RuntimeOsPlaceholder));
        OnPropertyChanged(nameof(ForcePatchOptions));
        OnPropertyChanged(nameof(ForcePatchDisplayName));
    }

    /// <summary>将高级选项写回全局服务（点击"触发路径检测并保存"或关闭窗口时应用）。</summary>
    public void Apply()
    {
        _patcher.BypassHash = BypassHash;
        _patcher.BypassTooLong = BypassTooLong;
        _patcher.BypassSamePath = BypassSamePath;
        ExternalTools.UseInstalledXDelta = UseInstalledXDelta;
        ExternalTools.UseInstalled7Zip = UseInstalled7Zip;
        _patcher.BypassRestoreWhenFailed = BypassRestoreWhenFailed;
        _patcher.ForcePatch = ForcePatchIndex;
        ExternalTools.XDeltaOverride = XDeltaOverride;
        ExternalTools.SevenZipOverride = SevenZipOverride;

        if (string.IsNullOrEmpty(OverrideOS))
        {
            GamePathFinder.OsName = RuntimeOs();
        }
        else
        {
            GamePathFinder.OsName = OverrideOS;
        }
        ExternalTools.ResetDefaults();

        if (string.IsNullOrEmpty(GitHubApiSource))
        {
            GitHubApi.ApiBase = "https://api.github.com";
        }
        else
        {
            GitHubApi.ApiBase = GitHubApiSource;
        }

        // 窗口缩放覆盖（对应 Godot _on_overridescale_value_changed）
        WindowScale.Scale = (int)Math.Round(OverrideScaleValue);
    }

    static string RuntimeOs()
    {
        if (OperatingSystem.IsWindows()) return "Windows";
        if (OperatingSystem.IsMacOS()) return "macOS";
        if (OperatingSystem.IsLinux()) return "Linux";
        return "Windows";
    }

    /// <summary>触发 DR 路径检测并保存。</summary>
    [RelayCommand]
    public void TriggerPathDetect()
    {
        var path = GamePathFinder.FindGamePath();
        if (path != "")
        {
            AppPaths.SaveGamePath(path);
            PathDetected?.Invoke(path);
        }
    }

    public event Action<string>? PathDetected;
}
