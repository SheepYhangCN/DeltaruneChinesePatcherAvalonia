using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace DeltaruneChinesePatcherAvalonia.Services;

/// <summary>文本为空（null 或 ""）时返回 true，用于输入框占位符的可见性。</summary>
public class EmptyToVisibleConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => string.IsNullOrEmpty(value as string);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
