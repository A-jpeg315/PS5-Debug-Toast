using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using PS5DebugToast.Core;
using PS5DebugToast.Desktop.ViewModels;
using PS5DebugToast.Desktop.Views;

namespace PS5DebugToast.Desktop;

public sealed partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            AppSettings settings = SettingsStore.LoadSettings();
            desktop.MainWindow = new MainWindow(new DesktopMainViewModel(settings));
        }
        base.OnFrameworkInitializationCompleted();
    }
}
