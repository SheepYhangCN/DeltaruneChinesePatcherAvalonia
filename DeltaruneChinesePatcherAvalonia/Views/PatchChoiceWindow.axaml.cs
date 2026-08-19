using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using DeltaruneChinesePatcherAvalonia.Services;
using DeltaruneChinesePatcherAvalonia.ViewModels;

namespace DeltaruneChinesePatcherAvalonia.Views;

public partial class PatchChoiceWindow : Window
{
    readonly MainViewModel _vm;
    readonly PatchChoiceRequest _request;
    bool _choiceMade;

    public PatchChoiceWindow(MainViewModel vm, PatchChoiceRequest request)
    {
        InitializeComponent();
        _vm = vm;
        _request = request;
        Title = LocalizationManager.Translate("locPatch");
        ContentText.Text = LocalizationManager.Translate(request.ContentKey)
            .Replace("{VER}", request.Version ?? "");
        BtnUseBackup.Content = LocalizationManager.Translate("locPatchBackup");
        BtnDirectly.Content = LocalizationManager.Translate("locPatchDirectly");
        // 按语言调整窗口尺寸（对应 Godot：en/ja 820x420，其他 640x360）× windowScale
        var loc = LocalizationManager.Locale;
        var designW = loc.StartsWith("en", StringComparison.Ordinal) || loc.StartsWith("ja", StringComparison.Ordinal) ? 820 : 640;
        var designH = loc.StartsWith("ja", StringComparison.Ordinal) ? 420 : 360;
        Width = designW * WindowScale.Scale;
        Height = designH * WindowScale.Scale;
    }

    async void BtnUseBackup_Click(object? sender, RoutedEventArgs e)
    {
        _choiceMade = true;
        Close();
        await _vm.PatchWithBackupAsync();
    }

    async void BtnDirectly_Click(object? sender, RoutedEventArgs e)
    {
        _choiceMade = true;
        Close();
        await _vm.PatchDirectlyAsync();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        // 未做选择直接关闭窗口时恢复输入
        if (!_choiceMade)
        {
            _vm.ReenableInput();
        }
    }
}
