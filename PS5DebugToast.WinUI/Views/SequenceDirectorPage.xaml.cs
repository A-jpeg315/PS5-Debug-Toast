using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PS5DebugToast.WinUI.ViewModels;

namespace PS5DebugToast.WinUI.Views;

public sealed partial class SequenceDirectorPage : UserControl
{
    public SequenceDirectorViewModel ViewModel { get; private set; } = null!;

    public SequenceDirectorPage()
    {
        InitializeComponent();
    }

    public void Initialize(SequenceDirectorViewModel vm)
    {
        ViewModel = vm;
        Bindings.Update();
    }

    public bool InvertBool(bool value) => !value;

    private async void TestStep_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is SequenceStepVm step)
        {
            await ViewModel.TestStepAsync(step);
        }
    }
}
