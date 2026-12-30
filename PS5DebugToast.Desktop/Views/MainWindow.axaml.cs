using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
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
        Classes.Set("HighContrastFocus", vm.HighContrastFocus);
        vm.HighContrastFocusChanged += enabled => Classes.Set("HighContrastFocus", enabled);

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
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
            {
                if (e.Key == Key.L)
                {
                    vm.ToggleLog();
                    e.Handled = true;
                    return;
                }
                int tabIdx = e.Key switch
                {
                    Key.D1 => 0,
                    Key.D2 => 1,
                    Key.D3 => 2,
                    Key.D4 => 3,
                    Key.D5 => 4,
                    _ => -1
                };
                if (tabIdx >= 0)
                {
                    vm.ActiveTabIndex = tabIdx;
                    e.Handled = true;
                    return;
                }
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

    private void HeaderHostBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is DesktopMainViewModel vm)
        {
            vm.CommitHostAndProbe(HeaderHostBox.Text, forceProbe: true);
        }
    }

    private void HeaderHostBox_LostFocus(object? sender, RoutedEventArgs e)
    {
        if (DataContext is DesktopMainViewModel vm)
        {
            vm.CommitHostAndProbe(HeaderHostBox.Text, forceProbe: false);
        }
    }

    private async void CopyDiagnostics_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not DesktopMainViewModel vm || Clipboard == null) return;
        try
        {
            await Clipboard.SetTextAsync(vm.BuildDiagnosticReport());
            vm.StatusBannerText = "Diagnostics copied to clipboard.";
        }
        catch (Exception ex)
        {
            vm.StatusBannerText = $"Copy failed: {ex.Message}";
        }
    }
}
