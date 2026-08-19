using System;
using Avalonia.Controls;
using Avalonia.Threading;
using DeltaruneChinesePatcherAvalonia.Services;
using DeltaruneChinesePatcherAvalonia.ViewModels;

namespace DeltaruneChinesePatcherAvalonia.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        LocalizationManager.LocaleChanged += UpdateTitle;
        UpdateTitle();
    }

    void UpdateTitle() => Title = LocalizationManager.Translate("locTitle");

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        TaskbarProgress.Attach(this);
        // 初始化窗口缩放并按缩放应用尺寸（对应 Godot windowScale + 窗口尺寸）
        WindowScale.Initialize(this);
        WindowScale.ScaleChanged += OnScaleChanged;
        ApplyWindowSize();
        if (Content is MainView view)
        {
            view.StartBackgroundAnimation();
        }
    }

    void OnScaleChanged() => ApplyWindowSize();

    void ApplyWindowSize()
    {
        var s = WindowScale.Scale;
        Width = 640 * s;
        Height = 480 * s;
        MinWidth = 640 * s;
        MinHeight = 480 * s;
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        WindowScale.ScaleChanged -= OnScaleChanged;
        LocalizationManager.LocaleChanged -= UpdateTitle;
        if (Content is MainView view)
        {
            view.StopBackgroundAnimation();
        }
        // 关闭时保存游戏路径（对应 Godot _Notification WMCloseRequest）
        if (DataContext is ViewModels.MainViewModel vm && !string.IsNullOrEmpty(vm.GamePath))
        {
            Services.AppPaths.SaveGamePath(vm.GamePath);
        }
    }
}
