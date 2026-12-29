using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PS5DebugToast.WinUI.ViewModels;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace PS5DebugToast.WinUI.Views;

public sealed partial class PresetDeckPage : UserControl
{
    public PresetDeckViewModel ViewModel { get; private set; } = null!;

    public PresetDeckPage()
    {
        InitializeComponent();
    }

    public void Initialize(PresetDeckViewModel vm)
    {
        ViewModel = vm;
        Bindings.Update();
    }

    public string GetCountLabel(int visible, int total) =>
        visible == total ? $"{total} presets" : $"{visible} of {total} presets";

    private void PresetGridView_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (PresetGridView.ItemsPanelRoot is ItemsWrapGrid wrap && e.NewSize.Width > 120)
        {
            double avail = e.NewSize.Width - 16;
            int cols = Math.Max(1, (int)(avail / 300));
            wrap.ItemWidth = Math.Max(240, Math.Floor(avail / cols) - 10);
        }
    }

    private void CategoryChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string cat)
        {
            ViewModel.SelectCategory(cat);
        }
    }

    private async void PresetCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is PresetCardVm card)
        {
            await ViewModel.ActivateCardAsync(card);
        }
    }

    private void FavoriteBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is PresetCardVm card)
        {
            ViewModel.ToggleFavorite(card);
        }
    }

    private void EditBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is PresetCardVm card)
        {
            ViewModel.EditInStudio(card);
        }
    }

    private void DeleteBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is PresetCardVm card)
        {
            ViewModel.DeletePreset(card);
        }
    }

    private async void ImportBtn_Click(object sender, RoutedEventArgs e)
    {
        if (App.CurrentMainWindow == null) return;
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".json");
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.CurrentMainWindow));
        StorageFile? file = await picker.PickSingleFileAsync();
        if (file != null)
        {
            ViewModel.ImportPresetsFromFile(file.Path);
        }
    }

    private async void ExportBtn_Click(object sender, RoutedEventArgs e)
    {
        if (App.CurrentMainWindow == null) return;
        var picker = new FileSavePicker { SuggestedFileName = "ps5_custom_presets" };
        picker.FileTypeChoices.Add("JSON", [".json"]);
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.CurrentMainWindow));
        StorageFile? file = await picker.PickSaveFileAsync();
        if (file != null)
        {
            ViewModel.ExportPresetsToFile(file.Path);
        }
    }
}
