using Avalonia.Controls;
using DeltaruneChinesePatcherAvalonia.Services;

namespace DeltaruneChinesePatcherAvalonia.Views;

public partial class Popup1225Window : Window
{
    public Popup1225Window()
    {
        InitializeComponent();
        ContentText.Text = LocalizationManager.Translate("loc1225");
    }
}
