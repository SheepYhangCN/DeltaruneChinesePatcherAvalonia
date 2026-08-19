using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using DeltaruneChinesePatcherAvalonia.Controls;

namespace DeltaruneChinesePatcherAvalonia.Services;

/// <summary>
/// 递归为控件树应用 Godot 版渲染选项：
///  - TextOptions.TextRenderingMode = Alias（关闭字体抗锯齿）
///  - RenderOptions.EdgeMode = Aliased（几何边缘硬边）
///  - RenderOptions.BitmapInterpolationMode = None（贴图最近邻，对应 Godot default_texture_filter=0）
/// 附加属性字段为 internal，无法在 XAML Style Setter 中引用，故在代码中统一设置。
/// </summary>
public static class PixelStyle
{
    public static void Apply(Visual root)
    {
        if (root is TextBlock or TextBox or Button or ComboBox or ComboBoxItem or MenuItem or ToolTip)
        {
            TextOptions.SetTextRenderingMode(root, TextRenderingMode.Alias);
        }
        if (root is Control)
        {
            RenderOptions.SetEdgeMode(root, EdgeMode.Aliased);
        }
        if (root is Image or Border or NineSlice or Panel or Window or ProgressBar or Grid)
        {
            RenderOptions.SetBitmapInterpolationMode(root, BitmapInterpolationMode.None);
        }
    }

    public static void ApplyRecursive(Visual root)
    {
        Apply(root);
        foreach (var child in root.GetVisualDescendants())
        {
            Apply(child);
        }
    }
}
