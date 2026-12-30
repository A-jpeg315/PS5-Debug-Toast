using Microsoft.UI.Xaml.Controls;
using PS5DebugToast.WinUI.ViewModels;

namespace PS5DebugToast.WinUI.Views;

public sealed partial class SettingsPage : UserControl
{
    public SettingsViewModel ViewModel { get; private set; } = null!;

    public SettingsPage()
    {
        InitializeComponent();
    }

    public void Initialize(SettingsViewModel vm)
    {
        ViewModel = vm;
        Bindings.Update();
    }
}
