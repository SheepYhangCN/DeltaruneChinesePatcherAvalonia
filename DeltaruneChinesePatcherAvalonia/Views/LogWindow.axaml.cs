using System;
using Avalonia.Controls;
using Avalonia.Threading;
using DeltaruneChinesePatcherAvalonia.Services;

namespace DeltaruneChinesePatcherAvalonia.Views;

public partial class LogWindow : Window
{
    public LogWindow()
    {
        InitializeComponent();
        Width = 960 * WindowScale.Scale;
        Height = 600 * WindowScale.Scale;
        Title = LocalizationManager.Translate("locLog");
        LogContent.Text = LogService.GetLogText();
        LogService.LogAdded += OnLogAdded;
    }

    void OnLogAdded(string line, LogLevel level)
    {
        Dispatcher.UIThread.Post(() => LogContent.Text += line + "\n");
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        LogService.LogAdded -= OnLogAdded;
    }
}
