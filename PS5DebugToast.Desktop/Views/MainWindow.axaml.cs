using Avalonia.Controls;
using PS5DebugToast.Desktop.ViewModels;

namespace PS5DebugToast.Desktop.Views;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    public MainWindow(DesktopMainViewModel vm) : this()
    {
        DataContext = vm;
        Closed += (_, _) =>
        {
            vm.PersistSettings();
            vm.Dispose();
        };
    }
}
