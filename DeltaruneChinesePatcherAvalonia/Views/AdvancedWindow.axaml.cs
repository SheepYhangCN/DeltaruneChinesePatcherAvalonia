using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using DeltaruneChinesePatcherAvalonia.Services;
using DeltaruneChinesePatcherAvalonia.ViewModels;

namespace DeltaruneChinesePatcherAvalonia.Views;

public partial class AdvancedWindow : Window
{
    readonly AdvancedViewModel _vm;
    readonly Action? _onClosed;

    public AdvancedWindow(AdvancedViewModel vm, Action? onClosed = null)
    {
        InitializeComponent();
        _vm = vm;
        _onClosed = onClosed;
        DataContext = vm;
        Width = 720 * WindowScale.Scale;
        Height = 860 * WindowScale.Scale;
        _vm.RefreshLocalizedTexts();
        LocalizationManager.LocaleChanged += OnLocaleChanged;
    }

    void OnLocaleChanged() => _vm.RefreshLocalizedTexts();

    /// <summary>强制补丁类型下拉菜单（对应 Godot OptionButton）。</summary>
    void BtnForcePatch_Click(object? sender, RoutedEventArgs e)
    {
        if (_vm == null) return;
        var menu = new ContextMenu();
        for (int i = 0; i < _vm.ForcePatchOptions.Count; i++)
        {
            var index = i;
            var item = new MenuItem { Header = _vm.ForcePatchOptions[index] };
            item.Click += (_, _) => _vm.SelectForcePatch(index);
            menu.Items.Add(item);
        }
        if (sender is Control c)
        {
            menu.PlacementTarget = c;
            menu.Open(c);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        LocalizationManager.LocaleChanged -= OnLocaleChanged;
        _vm.Apply();
        // 高级选项可能改变 os_name 等，关闭后重新初始化（对应 Godot _on_advanced_close_requested）
        _onClosed?.Invoke();
    }
}
