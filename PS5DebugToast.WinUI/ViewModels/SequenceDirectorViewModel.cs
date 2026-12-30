using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Controls;
using PS5DebugToast.Core;

namespace PS5DebugToast.WinUI.ViewModels;

public sealed partial class SequenceDirectorViewModel : ObservableObject, IDisposable
{
    private readonly MainViewModel _main;
    private readonly List<SequencePreset> _customSequences;
    private CancellationTokenSource? _cts;

    public Services.LocService Loc => _main.Loc;
    public ObservableCollection<SequencePreset> AllSequences { get; } = [];
    public ObservableCollection<SequenceStepVm> Steps { get; } = [];

    [ObservableProperty]
    public partial SequencePreset? SelectedSequence { get; set; }

    [ObservableProperty]
    public partial string ScriptText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial double DelaySeconds { get; set; } = 2.5;

    [ObservableProperty]
    public partial bool LoopEnabled { get; set; }

    [ObservableProperty]
    public partial bool IsRunning { get; set; }

    [ObservableProperty]
    public partial string ProgressText { get; set; } = "Idle";

    [ObservableProperty]
    public partial double ProgressPercent { get; set; }

    [ObservableProperty]
    public partial bool CanDeleteSelected { get; set; }

    [ObservableProperty]
    public partial string NewSequenceName { get; set; } = string.Empty;

    public SequenceDirectorViewModel(MainViewModel main)
    {
        _main = main;
        _customSequences = SettingsStore.LoadCustomSequences();
        ReloadDropdown(0);
    }

    private void ReloadDropdown(int selectIndex)
    {
        AllSequences.Clear();
        foreach (SequencePreset p in PresetCatalog.SequencePresets)
        {
            AllSequences.Add(p);
        }
        foreach (SequencePreset p in _customSequences)
        {
            AllSequences.Add(p);
        }
        if (AllSequences.Count > 0)
        {
            SelectedSequence = AllSequences[Math.Clamp(selectIndex, 0, AllSequences.Count - 1)];
        }
    }

    partial void OnSelectedSequenceChanged(SequencePreset? value)
    {
        if (value == null)
        {
            CanDeleteSelected = false;
            return;
        }
        CanDeleteSelected = value.IsCustom;
        DelaySeconds = (double)value.DelaySeconds;
        LoopEnabled = value.Loop;
        ScriptText = value.Script;
    }

    partial void OnScriptTextChanged(string value)
    {
        RebuildTimeline(-1);
    }

    public void RebuildTimeline(int activeIndex)
    {
        List<SequenceStep> parsed = PresetCatalog.ParseSequence(ScriptText);
        Steps.Clear();
        for (int i = 0; i < parsed.Count; i++)
        {
            Steps.Add(new SequenceStepVm(i, parsed[i]) { IsActive = i == activeIndex });
        }
        if (!IsRunning)
        {
            ProgressText = parsed.Count == 1 ? "1 step ready" : $"{parsed.Count} steps ready";
        }
    }

    private void HighlightStep(int activeIndex)
    {
        for (int i = 0; i < Steps.Count; i++)
        {
            Steps[i].IsActive = i == activeIndex;
        }
    }

    [RelayCommand]
    public async Task TestStepAsync(SequenceStepVm? stepVm)
    {
        if (stepVm == null) return;
        await _main.DispatchToastAsync(stepVm.Step.Title, stepVm.Step.Subtitle, stepVm.Step.IconKey, stepVm.Step.IconUri);
    }

    [RelayCommand]
    public void AppendStudioToast()
    {
        string title = SecurityGuard.SanitizeText(_main.Studio.TitleText, SecurityGuard.MaxTitleLength);
        if (string.IsNullOrEmpty(title)) return;
        string sub = SecurityGuard.SanitizeText(_main.Studio.SubtitleText, SecurityGuard.MaxSubtitleLength);
        string icon = _main.Studio.IsCustomUriSelected ? _main.Studio.CustomIconUri : _main.Studio.SelectedIconKey;
        string line = $"{title} | {sub} | {icon} | {DelaySeconds.ToString("0.0", CultureInfo.InvariantCulture)}";
        ScriptText = string.IsNullOrWhiteSpace(ScriptText) ? line : $"{ScriptText.TrimEnd()}{Environment.NewLine}{line}";
    }

    [RelayCommand]
    public async Task PlayAsync()
    {
        if (IsRunning) return;
        List<SequenceStep> parsed = PresetCatalog.ParseSequence(ScriptText);
        if (parsed.Count == 0)
        {
            _main.ShowBanner("Empty sequence", "Add at least one line in Title | Subtitle | Icon | Delay format.", InfoBarSeverity.Warning);
            return;
        }

        _cts = new CancellationTokenSource();
        CancellationToken ct = _cts.Token;
        IsRunning = true;

        try
        {
            int pass = 0;
            do
            {
                pass++;
                for (int i = 0; i < parsed.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    SequenceStep step = parsed[i];
                    _main.Enqueue(() =>
                    {
                        HighlightStep(i);
                        ProgressPercent = Math.Round((i + 1) * 100.0 / parsed.Count, 1);
                        ProgressText = LoopEnabled
                            ? $"Loop #{pass} · Step {i + 1}/{parsed.Count}"
                            : $"Step {i + 1}/{parsed.Count}";
                    });

                    await _main.DispatchToastAsync(step.Title, step.Subtitle, step.IconKey, step.IconUri, ct: ct)
                        .ConfigureAwait(false);

                    double minDelay = (double)PresetCatalog.MinSequenceDelaySeconds;
                    double waitSec = step.DelaySecondsOverride > 0 ? Math.Clamp((double)step.DelaySecondsOverride, minDelay, 60.0) : Math.Clamp(DelaySeconds, minDelay, 60.0);
                    if (i + 1 < parsed.Count || LoopEnabled)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(waitSec), ct).ConfigureAwait(false);
                    }
                }
            }
            while (LoopEnabled && !ct.IsCancellationRequested);

            _main.Enqueue(() =>
            {
                HighlightStep(-1);
                ProgressPercent = 0;
                ProgressText = "Completed";
            });
        }
        catch (OperationCanceledException)
        {
            _main.Enqueue(() =>
            {
                HighlightStep(-1);
                ProgressPercent = 0;
                ProgressText = "Stopped";
            });
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            _main.Enqueue(() => IsRunning = false);
        }
    }

    [RelayCommand]
    public void Stop()
    {
        _cts?.Cancel();
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    [RelayCommand]
    public void SaveCustomSequence()
    {
        string name = SecurityGuard.SanitizeText(NewSequenceName, 80);
        if (string.IsNullOrEmpty(name))
        {
            name = $"Custom {DateTime.Now:HH:mm}";
        }
        var seq = new SequencePreset(name, (decimal)Math.Clamp(DelaySeconds, (double)PresetCatalog.MinSequenceDelaySeconds, 60.0), ScriptText, LoopEnabled, true);
        _customSequences.Add(seq);
        SettingsStore.SaveCustomSequences(_customSequences);
        NewSequenceName = string.Empty;
        ReloadDropdown(AllSequences.Count);
        _main.ShowBanner("Saved sequence", $"Stored \"{name}\" in custom sequences.", InfoBarSeverity.Success);
    }

    [RelayCommand]
    public void DeleteSelectedSequence()
    {
        if (SelectedSequence == null || !SelectedSequence.IsCustom) return;
        string name = SelectedSequence.Name;
        _customSequences.Remove(SelectedSequence);
        SettingsStore.SaveCustomSequences(_customSequences);
        ReloadDropdown(0);
        _main.ShowBanner("Deleted sequence", $"Removed \"{name}\".", InfoBarSeverity.Informational);
    }
}
