using Avalonia.Controls;
using Avalonia.Input;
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
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                if (vm.IsSequenceRunning)
                {
                    vm.StopSequence();
                    e.Handled = true;
                }
                return;
            }
            if (e.Key >= Key.F1 && e.Key <= Key.F8 && vm.IsPresetsTab)
            {
                int idx = e.Key - Key.F1;
                e.Handled = true;
                _ = vm.FireHotkeyIndexAsync(idx);
            }
        };
        Closed += (_, _) =>
        {
            vm.PersistSettings();
            vm.Dispose();
        };
    }
}
