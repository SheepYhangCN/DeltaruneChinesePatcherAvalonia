using Avalonia.Controls;
using Avalonia.Interactivity;
using DeltaruneChinesePatcherAvalonia.Services;
using DeltaruneChinesePatcherAvalonia.ViewModels;

namespace DeltaruneChinesePatcherAvalonia.Views;

public partial class TutorialWindow : Window
{
    public TutorialWindow()
    {
        InitializeComponent();
        Width = 720 * WindowScale.Scale;
        Height = 600 * WindowScale.Scale;
        Title = LocalizationManager.Translate("locPleaseRead");
        TutorialContent.Text = LocalizationManager.Translate("locPleaseReadLabel");
        BtnTutorial.Content = LocalizationManager.Translate("locOpenTutorial");
        BtnConfirm.Content = LocalizationManager.Translate("locConfirmRead");
    }

    void BtnTutorial_Click(object? sender, RoutedEventArgs e)
    {
        MainViewModel.OpenUrl("https://www.bilibili.com/video/BV1AuZcBJE56");
    }

    void BtnConfirm_Click(object? sender, RoutedEventArgs e) => Close();
}
