using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace DeltaruneChinesePatcherAvalonia.Controls;

/// <summary>
/// 带描边的文字块：描边与文字共用同一个 FormattedText 几何，
/// 先绘制黑色描边轮廓，再填充文字本体，确保两者完全对齐。
/// 支持 TextAlignment / Padding / 多行换行，与 TextBlock 布局一致。
/// </summary>
public class OutlinedTextBlock : TextBlock
{
    public static readonly StyledProperty<IBrush?> OutlineBrushProperty =
        AvaloniaProperty.Register<OutlinedTextBlock, IBrush?>(nameof(OutlineBrush), Brushes.Black);

    public static readonly StyledProperty<double> OutlineThicknessProperty =
        AvaloniaProperty.Register<OutlinedTextBlock, double>(nameof(OutlineThickness), 1.0);

    public IBrush? OutlineBrush
    {
        get => GetValue(OutlineBrushProperty);
        set => SetValue(OutlineBrushProperty, value);
    }

    public double OutlineThickness
    {
        get => GetValue(OutlineThicknessProperty);
        set => SetValue(OutlineThicknessProperty, value);
    }

    static OutlinedTextBlock()
    {
        AffectsRender<OutlinedTextBlock>(OutlineBrushProperty, OutlineThicknessProperty, TextProperty,
            FontFamilyProperty, FontSizeProperty, FontWeightProperty, FontStyleProperty, FontStretchProperty,
            ForegroundProperty, TextAlignmentProperty, TextWrappingProperty, PaddingProperty, LineHeightProperty,
            LetterSpacingProperty);
    }

    protected override void RenderTextLayout(DrawingContext context, Point origin)
    {
        var hasOutline = OutlineThickness > 0 && OutlineBrush != null && !string.IsNullOrEmpty(Text);
        if (!hasOutline)
        {
            base.RenderTextLayout(context, origin);
            return;
        }

        try
        {
            var formatted = BuildFormattedText();
            var geometry = formatted.BuildGeometry(origin);
            if (geometry != null)
            {
                // 先画描边轮廓
                var pen = new Pen(OutlineBrush, OutlineThickness * 2, lineJoin: PenLineJoin.Round);
                context.DrawGeometry(null, pen, geometry);
                // 再填充文字本体（与描边同一几何，绝无偏移）
                context.DrawGeometry(Foreground ?? Brushes.White, null, geometry);
                return;
            }
        }
        catch
        {
            // 描边失败时退化为普通文字
        }
        base.RenderTextLayout(context, origin);
    }

    FormattedText BuildFormattedText()
    {
        var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        var formatted = new FormattedText(
            Text ?? "",
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            typeface,
            FontSize,
            Foreground ?? Brushes.White)
        {
            TextAlignment = TextAlignment,
            MaxTextWidth = Math.Max(0, Bounds.Width - Padding.Left - Padding.Right),
            MaxTextHeight = Math.Max(0, Bounds.Height - Padding.Top - Padding.Bottom),
        };
        if (LineHeight > 0) formatted.LineHeight = LineHeight;
        return formatted;
    }
}
