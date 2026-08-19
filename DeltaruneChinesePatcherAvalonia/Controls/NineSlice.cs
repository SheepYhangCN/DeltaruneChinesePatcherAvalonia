using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace DeltaruneChinesePatcherAvalonia.Controls;

/// <summary>
/// 九宫格贴图控件：把一张纹理按 3x3 切成九块绘制（四角原样、四边拉伸、中心拉伸），
/// 对应 Godot 的 StyleBoxTexture（texture_margin = 13）。同时应用 BitmapInterpolationMode.None
/// 关闭贴图抗锯齿，与 Godot project.godot 的 default_texture_filter=0 一致。
/// </summary>
public class NineSlice : Control
{
    public static readonly StyledProperty<IImage?> SourceProperty =
        AvaloniaProperty.Register<NineSlice, IImage?>(nameof(Source));

    public static readonly StyledProperty<double> SliceProperty =
        AvaloniaProperty.Register<NineSlice, double>(nameof(Slice), 13);

    public IImage? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public double Slice
    {
        get => GetValue(SliceProperty);
        set => SetValue(SliceProperty, value);
    }

    static NineSlice()
    {
        AffectsRender<NineSlice>(SourceProperty, SliceProperty);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (Source is not Bitmap bmp || Bounds.Width <= 0 || Bounds.Height <= 0)
            return;

        var slice = Math.Max(1, Slice);
        var srcW = bmp.PixelSize.Width;
        var srcH = bmp.PixelSize.Height;
        var s = Math.Min(slice, Math.Min(srcW / 3.0, srcH / 3.0));
        // 目标尺寸过小时自动收缩 slice，确保中心区域存在（避免小输入框只显示边线）
        s = Math.Min(s, Math.Min(Bounds.Width / 2.0, Bounds.Height / 2.0));

        var d = Bounds.Size;
        var dLeft = s;
        var dTop = s;
        var dRight = d.Width - s;
        var dBottom = d.Height - s;

        var sRight = srcW - s;
        var sBottom = srcH - s;

        // 关闭贴图插值（Nearest，对应 Godot default_texture_filter=0）
        var renderOptions = new RenderOptions
        {
            BitmapInterpolationMode = BitmapInterpolationMode.None,
        };

        void DrawRect(Rect dest, Rect src)
        {
            if (dest.Width <= 0 || dest.Height <= 0) return;
            using (context.PushRenderOptions(renderOptions))
            {
                context.DrawImage(bmp, src, dest);
            }
        }

        // 四角（原样）
        DrawRect(new Rect(0, 0, dLeft, dTop), new Rect(0, 0, s, s));
        DrawRect(new Rect(dRight, 0, d.Width - dRight, dTop), new Rect(sRight, 0, srcW - sRight, s));
        DrawRect(new Rect(0, dBottom, dLeft, d.Height - dBottom), new Rect(0, sBottom, s, srcH - sBottom));
        DrawRect(new Rect(dRight, dBottom, d.Width - dRight, d.Height - dBottom), new Rect(sRight, sBottom, srcW - sRight, srcH - sBottom));

        // 四边（拉伸）
        DrawRect(new Rect(dLeft, 0, dRight - dLeft, dTop), new Rect(s, 0, sRight - s, s));
        DrawRect(new Rect(dLeft, dBottom, dRight - dLeft, d.Height - dBottom), new Rect(s, sBottom, sRight - s, srcH - sBottom));
        DrawRect(new Rect(0, dTop, dLeft, dBottom - dTop), new Rect(0, s, s, sBottom - s));
        DrawRect(new Rect(dRight, dTop, d.Width - dRight, dBottom - dTop), new Rect(sRight, s, srcW - sRight, sBottom - s));

        // 中心（拉伸）
        DrawRect(new Rect(dLeft, dTop, dRight - dLeft, dBottom - dTop), new Rect(s, s, sRight - s, sBottom - s));
    }

    /// <summary>从 avares URI 加载贴图。</summary>
    public static Bitmap? LoadBitmap(string uri)
    {
        try
        {
            return new Bitmap(AssetLoader.Open(new Uri(uri)));
        }
        catch
        {
            return null;
        }
    }
}
