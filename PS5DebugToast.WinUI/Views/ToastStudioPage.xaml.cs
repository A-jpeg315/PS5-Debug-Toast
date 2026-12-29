using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PS5DebugToast.Core;
using PS5DebugToast.WinUI.ViewModels;

namespace PS5DebugToast.WinUI.Views;

public sealed partial class ToastStudioPage : UserControl
{
    public ToastStudioViewModel ViewModel { get; private set; } = null!;

    public ToastStudioPage()
    {
        InitializeComponent();
    }

    public void Initialize(ToastStudioViewModel vm)
    {
        ViewModel = vm;
        Bindings.Update();
    }

    public Brush GetFidelityBrush(bool isWarning) =>
        isWarning
            ? (Brush)Application.Current.Resources["StatusWarnBrush"]
            : (Brush)Application.Current.Resources["StatusOkBrush"];

    private void IconGalleryGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (IconGalleryGrid.ItemsPanelRoot is ItemsWrapGrid wrap && e.NewSize.Width > 160)
        {
            double cellW = Math.Floor((e.NewSize.Width - 2) / 8.0) - 6;
            wrap.ItemWidth = Math.Max(48, cellW);
        }
    }

    private void TrophyTier_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string tier)
        {
            ViewModel.FillTrophyTier(tier);
        }
    }

    private void ToastMode_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string mode)
        {
            ViewModel.SelectToastMode(mode);
        }
    }

    private void TrophyGrade_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string grade)
        {
            ViewModel.SelectTrophyGrade(grade);
        }
    }

    private void NativePreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is NativeSystemPreset preset)
        {
            ViewModel.ApplyNativePreset(preset);
        }
    }

    private void TokenChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string tok)
        {
            ViewModel.AppendToken(tok);
        }
    }

    private void IconTile_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string key)
        {
            ViewModel.SelectIcon(key);
        }
    }

    private void InteractiveTemplate_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is InteractivePreset tmpl)
        {
            ViewModel.ApplyInteractiveTemplate(tmpl);
        }
    }

    private async void RefireHistory_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is HistoryItemVm item)
        {
            await ViewModel.RefireHistoryAsync(item);
        }
    }
}
