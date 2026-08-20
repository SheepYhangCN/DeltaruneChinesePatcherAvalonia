using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DeltaruneChinesePatcherAvalonia.Services;
using DeltaruneChinesePatcherAvalonia.ViewModels;

namespace DeltaruneChinesePatcherAvalonia.Views;

public partial class MainView : UserControl
{
    MainViewModel? _vm;
    DispatcherTimer? _animTimer;
    List<Avalonia.Media.Imaging.Bitmap>? _animFrames;
    int _animFrame;

    static readonly string[] AnimFrames =
    [
        "avares://DeltaruneChinesePatcherAvalonia/Assets/Background/animation/anim0.png",
        "avares://DeltaruneChinesePatcherAvalonia/Assets/Background/animation/anim1.png",
        "avares://DeltaruneChinesePatcherAvalonia/Assets/Background/animation/anim2.png",
        "avares://DeltaruneChinesePatcherAvalonia/Assets/Background/animation/anim3.png",
        "avares://DeltaruneChinesePatcherAvalonia/Assets/Background/animation/anim4.png",
    ];

    public MainView()
    {
        InitializeComponent();
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DropEvent, OnDrop);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        // 显式加载背景图（确保 Source 有效）
        BgTop.Source = new Avalonia.Media.Imaging.Bitmap(
            Avalonia.Platform.AssetLoader.Open(new Uri("avares://DeltaruneChinesePatcherAvalonia/Assets/Background/static.png")));
        BgBottom.Source = new Avalonia.Media.Imaging.Bitmap(
            Avalonia.Platform.AssetLoader.Open(new Uri("avares://DeltaruneChinesePatcherAvalonia/Assets/Background/animation/anim0.png")));
        // macOS 布局适配：叹号/语言按钮下移 32px（对应 Godot _Ready 里 macOS 分支）
        if (OperatingSystem.IsMacOS())
        {
            BtnInfo.Margin = new Thickness(1, 32, 0, 0);
            BtnLanguage.Margin = new Thickness(0, 32, 0, 0);
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_vm != null)
        {
            _vm.RequestBrowse -= OnRequestBrowse;
            _vm.RequestPatchChoice -= OnRequestPatchChoice;
            _vm.RequestShowPopup -= OnRequestShowPopup;
            _vm.RequestShowReadme -= OnRequestShowReadme;
            _vm.RequestShowTutorial -= OnRequestShowTutorial;
            _vm.RequestShowAdvanced -= OnRequestShowAdvanced;
            _vm.RequestShowPopup1225 -= OnRequestShowPopup1225;
        }

        _vm = DataContext as MainViewModel;
        if (_vm != null)
        {
            _vm.RequestBrowse += OnRequestBrowse;
            _vm.RequestPatchChoice += OnRequestPatchChoice;
            _vm.RequestShowPopup += OnRequestShowPopup;
            _vm.RequestShowReadme += OnRequestShowReadme;
            _vm.RequestShowTutorial += OnRequestShowTutorial;
            _vm.RequestShowAdvanced += OnRequestShowAdvanced;
            _vm.RequestShowPopup1225 += OnRequestShowPopup1225;

            LocalizationManager.LocaleChanged += UpdateFontFamily;
            WindowScale.ScaleChanged += UpdateFontFamily;
            UpdateFontFamily();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        WindowScale.ScaleChanged -= UpdateFontFamily;
    }

    void UpdateFontFamily()
    {
        // 更新全局字体/字号资源：日语用 Dot-Shinonome 且字号 +1（对应 ThemeJa.tres），字号再按 windowScale 缩放
        var isJa = LocalizationManager.Locale.StartsWith("ja", StringComparison.Ordinal);
        var font = isJa
            ? "avares://DeltaruneChinesePatcherAvalonia/Assets/Dot-Shinonome.ttf#JF Dot Shinonome Gothic 14"
            : "avares://DeltaruneChinesePatcherAvalonia/Assets/DTM.otf#Determination Sans SimSun";
        var res = Application.Current?.Resources;
        if (res != null)
        {
            res["GameFont"] = new FontFamily(font);
            res["GameFontSize"] = (double)WindowScale.FontSize(27);
            res["GameFontSizeSmall"] = (double)WindowScale.FontSize(13);
        }
        // 缩放变化时同步更新背景图尺寸
        UpdateBackgroundScale();
    }

    /// <summary>背景图尺寸随窗口缩放动态调整（对应 Godot Background scale(2,2)）。</summary>
    void UpdateBackgroundScale()
    {
        var s = WindowScale.Scale;
        BgTop.Height = 520 * s;
        BgTop.Margin = new Thickness(0, -40 * s, 0, 0);
        BgBottom.Height = 140 * s;
    }

    // ---------- 拖拽 ----------

    void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = DragDropEffects.Copy;
    }

    void OnDrop(object? sender, DragEventArgs e)
    {
        if (_vm == null) return;
        var files = e.DataTransfer.TryGetFiles()
            .Select(f => f.TryGetLocalPath() ?? "")
            .Where(p => p.Length > 0)
            .ToArray();
        if (files.Length > 0)
        {
            _vm.DragPatchFiles(files);
        }
    }
    // ---------- 按钮事件 ----------

    void BtnInfo_Click(object? sender, RoutedEventArgs e) => _vm?.InfoCommand.Execute(null);

    /// <summary>语言选择下拉菜单（对应 Godot ComboLanguage）。</summary>
    void BtnLanguage_Click(object? sender, RoutedEventArgs e)
    {
        if (_vm == null) return;
        var menu = new ContextMenu();
        foreach (var locale in LocalizationManager.AvailableLocales)
        {
            var item = new MenuItem
            {
                Header = LocalizationManager.GetLanguageDisplayName(locale),
            };
            item.Click += (_, _) => _vm.ChangeLanguage(locale);
            menu.Items.Add(item);
        }
        if (sender is Control c)
        {
            menu.PlacementTarget = c;
            menu.Open(c);
        }
    }

    void TextPatcherVersion_Click(object? sender, RoutedEventArgs e) => _vm?.OpenAdvancedCommand.Execute(null);

    void BtnUpdatePatcher_Click(object? sender, RoutedEventArgs e) => _vm?.UpdatePatcherCommand.Execute(null);

    /// <summary>运行游戏下拉菜单。</summary>
    void BtnRun_Click(object? sender, RoutedEventArgs e)
    {
        if (_vm == null) return;
        var menu = new ContextMenu();

        var header = new MenuItem { Header = LocalizationManager.Translate("locRungame"), IsEnabled = false };
        var fullSteam = new MenuItem { Header = LocalizationManager.Translate("locFullSteam") };
        fullSteam.Click += (_, _) => _vm.RunGame(1);
        var demoSteam = new MenuItem { Header = LocalizationManager.Translate("locDemoSteam") };
        demoSteam.Click += (_, _) => _vm.RunGame(2);
        var withoutSteam = new MenuItem
        {
            Header = LocalizationManager.Translate("locWithoutSteam"),
            IsEnabled = _vm.RunWithoutSteamEnabled,
        };
        withoutSteam.Click += (_, _) => _vm.RunGame(3);

        menu.Items.Add(header);
        menu.Items.Add(fullSteam);
        menu.Items.Add(demoSteam);
        menu.Items.Add(withoutSteam);

        if (sender is Control c)
        {
            menu.PlacementTarget = c;
            menu.Open(c);
        }
    }

    /// <summary>更新补丁下拉菜单（完整版 / Demo 的自动下载与浏览器下载）。</summary>
    void BtnUpdatePatch_Click(object? sender, RoutedEventArgs e)
    {
        if (_vm == null) return;
        var menu = new ContextMenu();

        var headerFull = new MenuItem { Header = LocalizationManager.Translate("locUpdatePatch"), IsEnabled = false };
        var autoFull = new MenuItem { Header = LocalizationManager.Translate("locUpdatePatchAuto") };
        autoFull.Click += async (_, _) => await _vm.UpdatePatchSelectedAsync(1);
        var browserFull = new MenuItem { Header = LocalizationManager.Translate("locUpdatePatchBrowser") };
        browserFull.Click += async (_, _) => await _vm.UpdatePatchSelectedAsync(2);

        var headerDemo = new MenuItem { Header = LocalizationManager.Translate("locUpdateDemoPatch"), IsEnabled = false };
        var autoDemo = new MenuItem { Header = LocalizationManager.Translate("locUpdatePatchAuto") };
        autoDemo.Click += async (_, _) => await _vm.UpdatePatchSelectedAsync(4);
        var browserDemo = new MenuItem { Header = LocalizationManager.Translate("locUpdatePatchBrowser") };
        browserDemo.Click += async (_, _) => await _vm.UpdatePatchSelectedAsync(5);

        menu.Items.Add(headerFull);
        menu.Items.Add(autoFull);
        menu.Items.Add(browserFull);
        menu.Items.Add(new Separator());
        menu.Items.Add(headerDemo);
        menu.Items.Add(autoDemo);
        menu.Items.Add(browserDemo);

        if (sender is Control c)
        {
            menu.PlacementTarget = c;
            menu.Open(c);
        }
    }

    // ---------- 事件回调（弹窗等） ----------

    async void OnRequestBrowse()
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel == null) return;
        var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = LocalizationManager.Translate("locSelectDRDir"),
            AllowMultiple = false,
        });
        var folder = folders.FirstOrDefault();
        if (folder != null && _vm != null)
        {
            var path = folder.TryGetLocalPath();
            if (path != null) _vm.OnDirectorySelected(path);
        }
    }

    void OnRequestPatchChoice(PatchChoiceRequest request)
    {
        if (_vm == null) return;
        var window = new PatchChoiceWindow(_vm, request);
        window.Opened += (_, _) => PixelStyle.ApplyRecursive(window);
        window.Show(GetWindow()!);
    }

    void OnRequestShowPopup(PopupRequest request)
    {
        var owner = GetWindow();

        // 先显示日志窗口，再显示结果窗口（对应 Godot 版 line 1578-1579：
        // nodeWindowLog.Show(); nodeWindowPopup.Show(); 后显示的 Popup 在最上层）
        if (request.ShowLog)
        {
            var log = new LogWindow();
            log.Opened += (_, _) => PixelStyle.ApplyRecursive(log);
            if (owner != null) log.Show(owner);
            else log.Show();
        }

        var window = new PopupWindow(request);
        window.Opened += (_, _) => PixelStyle.ApplyRecursive(window);
        if (owner != null) window.Show(owner);
        else window.Show();
    }

    void OnRequestShowReadme(string content)
    {
        var owner = GetWindow();
        var window = new ReadmeWindow(content);
        window.Opened += (_, _) => PixelStyle.ApplyRecursive(window);
        if (owner != null) window.Show(owner);
        else window.Show();
    }

    void OnRequestShowTutorial()
    {
        var owner = GetWindow();
        var window = new TutorialWindow();
        window.Opened += (_, _) => PixelStyle.ApplyRecursive(window);
        if (owner != null) window.Show(owner);
        else window.Show();
    }

    void OnRequestShowAdvanced(AdvancedViewModel vm)
    {
        var owner = GetWindow();
        var window = new AdvancedWindow(vm, () => { if (_vm != null) _ = _vm.ReInitAsync(); });
        window.Opened += (_, _) => PixelStyle.ApplyRecursive(window);
        if (owner != null) window.Show(owner);
        else window.Show();
    }

    void OnRequestShowPopup1225()
    {
        var owner = GetWindow();
        var window = new Popup1225Window();
        window.Opened += (_, _) => PixelStyle.ApplyRecursive(window);
        if (owner != null) window.Show(owner);
        else window.Show();
    }

    Window? GetWindow()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            return desktop.MainWindow;
        }
        return VisualRoot as Window;
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
    }

    /// <summary>启动背景动画（由 MainWindow 在加载完成后调用）。</summary>
    public void StartBackgroundAnimation()
    {
        if (_animTimer != null) return;
        // 预加载所有帧，避免动画时反复创建 Bitmap
        var frames = new List<Avalonia.Media.Imaging.Bitmap>(AnimFrames.Length);
        foreach (var uri in AnimFrames)
        {
            frames.Add(new Avalonia.Media.Imaging.Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri(uri))));
        }
        _animFrames = frames;
        BgBottom.Source = frames[0];
        _animTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _animTimer.Tick += (_, _) =>
        {
            _animFrame = (_animFrame + 1) % _animFrames.Count;
            BgBottom.Source = _animFrames[_animFrame];
        };
        _animTimer.Start();
    }

    public void StopBackgroundAnimation()
    {
        _animTimer?.Stop();
        _animTimer = null;
        _animFrames?.Clear();
        _animFrames = null;
    }
}
