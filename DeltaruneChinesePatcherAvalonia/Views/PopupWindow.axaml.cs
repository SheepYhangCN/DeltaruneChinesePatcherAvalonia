using Avalonia.Controls;
using DeltaruneChinesePatcherAvalonia.Services;
using DeltaruneChinesePatcherAvalonia.ViewModels;

namespace DeltaruneChinesePatcherAvalonia.Views;

public partial class PopupWindow : Window
{
    public PopupWindow(PopupRequest request)
    {
        InitializeComponent();
        Title = request.Title;
        ContentText.Text = request.Content;
        // 尺寸 = 设计尺寸 × windowScale（对应 Godot popup_size * windowScale）
        var s = WindowScale.Scale;
        Width = (request.Size?.Width ?? 480) * s;
        Height = (request.Size?.Height ?? 260) * s;
    }
}
