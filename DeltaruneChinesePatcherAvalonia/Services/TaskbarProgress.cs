using System;
using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace DeltaruneChinesePatcherAvalonia.Services;

/// <summary>任务栏进度状态（对应 Windows TBPFLAG）。</summary>
public enum TaskbarProgressState
{
    NoProgress = 0,
    Indeterminate = 1,
    Normal = 2,
    Error = 4,
    Paused = 8,
}

/// <summary>
/// 任务栏进度（Windows ITaskbarList3）。对应 Godot 版的
/// DisplayServer.WindowSetTaskbarProgressState / WindowSetTaskbarProgressValue。
/// 非 Windows 平台为 no-op。
/// </summary>
public static class TaskbarProgress
{
    static IntPtr _hwnd;
    static ITaskbarList3? _taskbar;

    [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090")]
    class TaskbarList
    {
    }

    [ComImport, Guid("ea1afb91-9e28-4b86-90e9-9e9f8a5eefaf"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ITaskbarList3
    {
        // ITaskbarList
        void HrInit();
        void AddTab(IntPtr hwnd);
        void DeleteTab(IntPtr hwnd);
        void ActivateTab(IntPtr hwnd);
        void SetActiveAlt(IntPtr hwnd);
        // ITaskbarList2
        void MarkFullscreenWindow(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool fullscreen);
        // ITaskbarList3
        void SetProgressValue(IntPtr hwnd, ulong completed, ulong total);
        void SetProgressState(IntPtr hwnd, int state);
        void RegisterTab(IntPtr hwndTab, IntPtr hwndMDI);
        void UnregisterTab(IntPtr hwndTab);
        void SetTabOrder(IntPtr hwndTab, IntPtr hwndInsertBefore);
        void SetTabActive(IntPtr hwndTab, IntPtr hwndMDI, uint reserved);
        void ThumbBarAddButtons(IntPtr hwnd, uint cButtons, IntPtr pButton);
        void ThumbBarUpdateButtons(IntPtr hwnd, uint cButtons, IntPtr pButton);
        void ThumbBarSetImageList(IntPtr hwnd, IntPtr himl);
        void SetOverlayIcon(IntPtr hwnd, IntPtr hicon, IntPtr lpszTitle);
        void SetThumbnailTooltip(IntPtr hwnd, [MarshalAs(UnmanagedType.LPWStr)] string pszTip);
        void SetThumbnailClip(IntPtr hwnd, IntPtr prc);
    }

    /// <summary>绑定主窗口句柄（窗口打开后调用）。</summary>
    public static void Attach(Window window)
    {
        if (!OperatingSystem.IsWindows()) return;
        var handle = window.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        if (handle == IntPtr.Zero) return;
        _hwnd = handle;
        try
        {
            _taskbar = (ITaskbarList3)new TaskbarList();
            _taskbar.HrInit();
        }
        catch
        {
            _taskbar = null;
        }
    }

    public static void SetProgressState(TaskbarProgressState state)
    {
        if (_taskbar == null || _hwnd == IntPtr.Zero) return;
        try
        {
            _taskbar.SetProgressState(_hwnd, (int)state);
        }
        catch
        {
        }
    }

    public static void SetProgressValue(double completed, double total)
    {
        if (_taskbar == null || _hwnd == IntPtr.Zero || total <= 0) return;
        var value = (ulong)Math.Clamp(completed / total * 1000, 0, 1000);
        try
        {
            _taskbar.SetProgressValue(_hwnd, value, 1000);
        }
        catch
        {
        }
    }
}
