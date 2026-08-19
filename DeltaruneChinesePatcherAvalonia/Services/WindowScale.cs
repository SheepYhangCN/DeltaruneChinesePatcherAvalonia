using System;
using Avalonia.Controls;

namespace DeltaruneChinesePatcherAvalonia.Services;

/// <summary>
/// 窗口缩放比例（对应 Godot 版 windowScale）：
/// 初始按屏幕可用高度计算（可用高度 / 720，最小 1），高级窗口的「覆盖窗口缩放」可手动调整。
/// 字号按 Godot FontSize() 规则缩放。
/// </summary>
public static class WindowScale
{
    static int _scale = 1;

    /// <summary>缩放变化时触发（用于刷新字号资源与窗口尺寸）。</summary>
    public static event Action? ScaleChanged;

    public static int Scale
    {
        get => _scale;
        set
        {
            var v = Math.Max(1, value);
            if (v == _scale) return;
            _scale = v;
            ScaleChanged?.Invoke();
        }
    }

    /// <summary>按屏幕可用高度计算初始缩放（对应 Godot line 150：usableHeight / 720）。</summary>
    public static void Initialize(WindowBase window)
    {
        try
        {
            var screens = window.Screens;
            if (screens != null)
            {
                var usable = screens.ScreenFromWindow(window)?.WorkingArea
                    ?? screens.Primary?.WorkingArea;
                if (usable.HasValue)
                {
                    _scale = Math.Max((int)Math.Floor(usable.Value.Height / 720d), 1);
                    return;
                }
            }
        }
        catch
        {
        }
        _scale = 1;
    }

    /// <summary>字号缩放（对应 Godot FontSize(size, windowScale)）。</summary>
    public static int FontSize(int size)
    {
        if (LocalizationManager.Locale.StartsWith("ja", StringComparison.Ordinal))
        {
            return (size + 1) * _scale;
        }
        if (_scale == 1)
        {
            return size;
        }
        if (size % 13 == 0)
        {
            return size * _scale + 1;
        }
        if ((size - 1) % 13 == 0)
        {
            return (size - 1) * _scale;
        }
        return size * _scale;
    }
}
