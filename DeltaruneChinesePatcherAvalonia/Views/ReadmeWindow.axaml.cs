using Avalonia.Controls;
using Avalonia.Interactivity;
using DeltaruneChinesePatcherAvalonia.Services;

namespace DeltaruneChinesePatcherAvalonia.Views;

public partial class ReadmeWindow : Window
{
    public ReadmeWindow(string content)
    {
        InitializeComponent();
        Width = 960 * WindowScale.Scale;
        Height = 600 * WindowScale.Scale;
        Title = LocalizationManager.Translate("locReadme");
        ReadmeContent.Text = content;
    }

    void Ok_Click(object? sender, RoutedEventArgs e) => Close();
}
