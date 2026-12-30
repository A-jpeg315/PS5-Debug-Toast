using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using PS5DebugToast.WinUI.ViewModels;

namespace PS5DebugToast.WinUI.Controls;

public sealed partial class ToasterMascotControl : UserControl
{
    public static readonly DependencyProperty StateProperty =
        DependencyProperty.Register(
            nameof(State),
            typeof(ToasterState),
            typeof(ToasterMascotControl),
            new PropertyMetadata(ToasterState.Sleeping, OnStateChanged));

    public static readonly DependencyProperty PopNonceProperty =
        DependencyProperty.Register(
            nameof(PopNonce),
            typeof(int),
            typeof(ToasterMascotControl),
            new PropertyMetadata(0, OnPopNonceChanged));

    public static readonly DependencyProperty ReduceMotionProperty =
        DependencyProperty.Register(
            nameof(ReduceMotion),
            typeof(bool),
            typeof(ToasterMascotControl),
            new PropertyMetadata(false, OnReduceMotionChanged));

    public ToasterState State
    {
        get => (ToasterState)GetValue(StateProperty);
        set => SetValue(StateProperty, value);
    }

    public int PopNonce
    {
        get => (int)GetValue(PopNonceProperty);
        set => SetValue(PopNonceProperty, value);
    }

    public bool ReduceMotion
    {
        get => (bool)GetValue(ReduceMotionProperty);
        set => SetValue(ReduceMotionProperty, value);
    }

    private Storyboard? _transitionSb;
    private Storyboard? _ambientSb;
    private Storyboard? _clickBurstSb;
    private CancellationTokenSource? _sequenceCts;
    private ToasterState _visualState = ToasterState.Sleeping;
    private bool _isLoaded;
    private bool _isPreviewing;

    public ToasterMascotControl()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        PointerPressed += OnPointerPressed;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _isLoaded = true;
        ApplyState(State, animatePopSequence: false, immediate: true);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _isLoaded = false;
        CancelSequence();
        StopAllStoryboards();
    }

    private static void OnStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ToasterMascotControl ctrl && ctrl._isLoaded)
        {
            ctrl.CancelSequence();
            ctrl._isPreviewing = false;
            var prev = (ToasterState)e.OldValue;
            var next = (ToasterState)e.NewValue;
            bool shouldRunCookBeat = next == ToasterState.Popped && prev == ToasterState.Sleeping;
            ctrl.ApplyState(next, animatePopSequence: shouldRunCookBeat, immediate: false);
        }
    }

    private static void OnPopNonceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ToasterMascotControl ctrl && ctrl._isLoaded && !ctrl._isPreviewing && !ctrl.ReduceMotion && ctrl.State == ToasterState.Popped)
        {
            ctrl.CancelSequence();
            // Re-celebrate a crisp click & pop without dropping back into a long sleep.
            ctrl.PlayPopClick(fromCookPosition: ctrl._visualState == ToasterState.Cooking);
        }
    }

    private static void OnReduceMotionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ToasterMascotControl ctrl && ctrl._isLoaded)
        {
            ctrl.CancelSequence();
            ctrl._isPreviewing = false;
            bool reduce = (bool)e.NewValue;
            ctrl.ApplyState(ctrl.State, animatePopSequence: false, immediate: reduce);
        }
    }

    private async void OnPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (_isPreviewing || !_isLoaded || ReduceMotion) return;
        _isPreviewing = true;
        CancelSequence();
        _sequenceCts = new CancellationTokenSource();
        CancellationToken ct = _sequenceCts.Token;
        ToasterState returnState = State;

        try
        {
            ApplyState(ToasterState.Cooking, animatePopSequence: false, immediate: false);
            await Task.Delay(850, ct);
            if (!_isLoaded || ct.IsCancellationRequested) return;
            PlayPopClick(fromCookPosition: true);
            await Task.Delay(1600, ct);
            if (!_isLoaded || ct.IsCancellationRequested) return;
            ApplyState(State, animatePopSequence: false, immediate: false);
        }
        catch (OperationCanceledException)
        {
            // Cancelled by real state change or unload.
        }
        finally
        {
            _isPreviewing = false;
            _ = returnState;
        }
    }

    private void CancelSequence()
    {
        CancellationTokenSource? cts = Interlocked.Exchange(ref _sequenceCts, null);
        if (cts != null)
        {
            try { cts.Cancel(); } catch { }
            cts.Dispose();
        }
    }

    private void StopAllStoryboards()
    {
        _transitionSb?.Stop();
        _transitionSb = null;
        _ambientSb?.Stop();
        _ambientSb = null;
        _clickBurstSb?.Stop();
        _clickBurstSb = null;
    }

    private void ApplyState(ToasterState state, bool animatePopSequence, bool immediate)
    {
        if (!_isLoaded) return;
        if (ReduceMotion)
        {
            CancelSequence();
            StopAllStoryboards();
            _visualState = state;
            SnapToState(state);
            return;
        }
        if (state == ToasterState.Popped && animatePopSequence && !immediate)
        {
            _ = RunQuickCookThenPopAsync();
            return;
        }

        _visualState = state;
        _transitionSb?.Stop();
        _ambientSb?.Stop();

        if (immediate)
        {
            SnapToState(state);
            StartAmbientLoop(state);
            return;
        }

        switch (state)
        {
            case ToasterState.Sleeping:
                TransitionToSleeping();
                break;
            case ToasterState.Cooking:
                TransitionToCooking();
                break;
            case ToasterState.Popped:
                PlayPopClick(fromCookPosition: true);
                break;
            case ToasterState.Burnt:
                TransitionToBurnt();
                break;
        }
    }

    private async Task RunQuickCookThenPopAsync()
    {
        CancelSequence();
        _sequenceCts = new CancellationTokenSource();
        CancellationToken ct = _sequenceCts.Token;
        try
        {
            TransitionToCooking();
            await Task.Delay(280, ct);
            if (!_isLoaded || ct.IsCancellationRequested) return;
            PlayPopClick(fromCookPosition: true);
        }
        catch (OperationCanceledException)
        {
            // Superseded by newer state change.
        }
    }

    private void SnapToState(ToasterState state)
    {
        BreadAmbientTransform.TranslateX = 0;
        BreadAmbientTransform.TranslateY = 0;
        ToasterBodyTransform.TranslateX = 0;
        ToasterBodyTransform.TranslateY = 0;
        BreadStateTransform.ScaleX = 1;
        BreadStateTransform.ScaleY = 1;
        ClickBurstGroup.Opacity = 0;

        SetGroupVisibilities(state);

        switch (state)
        {
            case ToasterState.Sleeping:
                BreadStateTransform.TranslateY = 20;
                BreadStateTransform.Rotation = 0;
                LeverTransform.TranslateY = 0;
                break;
            case ToasterState.Cooking:
                BreadStateTransform.TranslateY = 38;
                BreadStateTransform.Rotation = 0;
                LeverTransform.TranslateY = 22;
                break;
            case ToasterState.Popped:
                BreadStateTransform.TranslateY = 0;
                BreadStateTransform.Rotation = 0;
                LeverTransform.TranslateY = 0;
                break;
            case ToasterState.Burnt:
                BreadStateTransform.TranslateY = 5;
                BreadStateTransform.Rotation = -7;
                LeverTransform.TranslateY = 0;
                break;
        }
    }

    private void SetGroupVisibilities(ToasterState state)
    {
        BreadSleepingVisual.Opacity = state == ToasterState.Sleeping ? 1 : 0;
        BreadCookedVisual.Opacity = state == ToasterState.Popped ? 1 : 0;
        BreadBurntVisual.Opacity = state == ToasterState.Burnt ? 1 : 0;

        GlowSleep.Opacity = state == ToasterState.Sleeping ? 1 : 0;
        GlowCook.Opacity = state == ToasterState.Cooking ? 1 : 0;
        GlowPop.Opacity = state == ToasterState.Popped ? 1 : 0;
        GlowBurnt.Opacity = state == ToasterState.Burnt ? 1 : 0;

        LedSleep.Opacity = state == ToasterState.Sleeping ? 1 : 0;
        LedCook.Opacity = state == ToasterState.Cooking ? 1 : 0;
        LedPop.Opacity = state == ToasterState.Popped ? 1 : 0;
        LedBurnt.Opacity = state == ToasterState.Burnt ? 1 : 0;

        CoilGlowGroup.Opacity = state == ToasterState.Cooking ? 0.9 : 0;
        SleepZzzGroup.Opacity = state == ToasterState.Sleeping ? 1 : 0;
        CookSteamGroup.Opacity = state == ToasterState.Cooking ? 1 : 0;
        PopSparklesGroup.Opacity = state == ToasterState.Popped ? 1 : 0;
        BurntSmokeGroup.Opacity = state == ToasterState.Burnt ? 1 : 0;
    }

    private void TransitionToSleeping()
    {
        _visualState = ToasterState.Sleeping;
        var sb = new Storyboard();

        AddDoubleAnim(sb, BreadStateTransform, "TranslateY", 20, 420, new CubicEase { EasingMode = EasingMode.EaseInOut });
        AddDoubleAnim(sb, BreadStateTransform, "Rotation", 0, 320, new CubicEase { EasingMode = EasingMode.EaseOut });
        AddDoubleAnim(sb, BreadStateTransform, "ScaleX", 1, 260);
        AddDoubleAnim(sb, BreadStateTransform, "ScaleY", 1, 260);
        AddDoubleAnim(sb, LeverTransform, "TranslateY", 0, 260, new CubicEase { EasingMode = EasingMode.EaseOut });
        AddDoubleAnim(sb, ToasterBodyTransform, "TranslateX", 0, 180);
        AddDoubleAnim(sb, ToasterBodyTransform, "TranslateY", 0, 180);

        AddFadeSet(sb, BreadSleepingVisual, 1, 280);
        AddFadeSet(sb, BreadCookedVisual, 0, 220);
        AddFadeSet(sb, BreadBurntVisual, 0, 220);
        AddFadeSet(sb, GlowSleep, 1, 320);
        AddFadeSet(sb, GlowCook, 0, 260);
        AddFadeSet(sb, GlowPop, 0, 260);
        AddFadeSet(sb, GlowBurnt, 0, 260);
        AddFadeSet(sb, LedSleep, 1, 200);
        AddFadeSet(sb, LedCook, 0, 180);
        AddFadeSet(sb, LedPop, 0, 180);
        AddFadeSet(sb, LedBurnt, 0, 180);
        AddFadeSet(sb, CoilGlowGroup, 0, 220);
        AddFadeSet(sb, SleepZzzGroup, 1, 260);
        AddFadeSet(sb, CookSteamGroup, 0, 200);
        AddFadeSet(sb, PopSparklesGroup, 0, 200);
        AddFadeSet(sb, BurntSmokeGroup, 0, 200);

        _transitionSb = sb;
        sb.Begin();
        StartAmbientLoop(ToasterState.Sleeping);
    }

    private void TransitionToCooking()
    {
        _visualState = ToasterState.Cooking;
        var sb = new Storyboard();

        AddDoubleAnim(sb, LeverTransform, "TranslateY", 22, 240, new CubicEase { EasingMode = EasingMode.EaseInOut });
        AddDoubleAnim(sb, BreadStateTransform, "TranslateY", 38, 300, new CubicEase { EasingMode = EasingMode.EaseIn });
        AddDoubleAnim(sb, BreadStateTransform, "Rotation", 0, 220);
        AddDoubleAnim(sb, BreadStateTransform, "ScaleX", 1, 200);
        AddDoubleAnim(sb, BreadStateTransform, "ScaleY", 1, 200);
        AddDoubleAnim(sb, ToasterBodyTransform, "TranslateX", 0, 120);

        // Subtle dip as the lever locks in
        var dip = new DoubleAnimationUsingKeyFrames();
        dip.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(160), Value = 2.0 });
        dip.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(320), Value = 0 });
        Storyboard.SetTarget(dip, ToasterBodyTransform);
        Storyboard.SetTargetProperty(dip, "TranslateY");
        sb.Children.Add(dip);

        AddFadeSet(sb, BreadSleepingVisual, 1, 180);
        AddFadeSet(sb, BreadCookedVisual, 0, 160);
        AddFadeSet(sb, BreadBurntVisual, 0, 160);
        AddFadeSet(sb, GlowSleep, 0, 240);
        AddFadeSet(sb, GlowCook, 1, 280);
        AddFadeSet(sb, GlowPop, 0, 220);
        AddFadeSet(sb, GlowBurnt, 0, 220);
        AddFadeSet(sb, LedSleep, 0, 160);
        AddFadeSet(sb, LedCook, 1, 180);
        AddFadeSet(sb, LedPop, 0, 160);
        AddFadeSet(sb, LedBurnt, 0, 160);
        AddFadeSet(sb, CoilGlowGroup, 0.9, 260);
        AddFadeSet(sb, SleepZzzGroup, 0, 180);
        AddFadeSet(sb, CookSteamGroup, 1, 220);
        AddFadeSet(sb, PopSparklesGroup, 0, 160);
        AddFadeSet(sb, BurntSmokeGroup, 0, 160);

        _transitionSb = sb;
        sb.Begin();
        StartAmbientLoop(ToasterState.Cooking);
    }

    private void PlayPopClick(bool fromCookPosition)
    {
        _visualState = ToasterState.Popped;
        _transitionSb?.Stop();
        _ambientSb?.Stop();

        if (fromCookPosition)
        {
            BreadStateTransform.TranslateY = Math.Max(BreadStateTransform.TranslateY, 26);
        }

        var sb = new Storyboard();

        // Crisp lever snap-up with springy overshoot!
        AddDoubleAnim(sb, LeverTransform, "TranslateY", 0, 220, new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.55 });

        // Bread rockets up with spring overshoot + subtle squash-and-stretch!
        AddDoubleAnim(sb, BreadStateTransform, "TranslateY", 0, 480, new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.7 });
        AddDoubleAnim(sb, BreadStateTransform, "Rotation", 0, 260);

        var sx = new DoubleAnimationUsingKeyFrames();
        sx.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(0), Value = 0.92 });
        sx.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(180), Value = 1.06 });
        sx.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(360), Value = 1.0 });
        Storyboard.SetTarget(sx, BreadStateTransform);
        Storyboard.SetTargetProperty(sx, "ScaleX");
        sb.Children.Add(sx);

        var sy = new DoubleAnimationUsingKeyFrames();
        sy.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(0), Value = 1.09 });
        sy.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(180), Value = 0.95 });
        sy.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(360), Value = 1.0 });
        Storyboard.SetTarget(sy, BreadStateTransform);
        Storyboard.SetTargetProperty(sy, "ScaleY");
        sb.Children.Add(sy);

        // Toaster body recoil when toast pops!
        var recoil = new DoubleAnimationUsingKeyFrames();
        recoil.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(80), Value = -2.6 });
        recoil.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(220), Value = 1.2 });
        recoil.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(340), Value = 0 });
        Storyboard.SetTarget(recoil, ToasterBodyTransform);
        Storyboard.SetTargetProperty(recoil, "TranslateY");
        sb.Children.Add(recoil);
        AddDoubleAnim(sb, ToasterBodyTransform, "TranslateX", 0, 120);

        AddFadeSet(sb, BreadSleepingVisual, 0, 140);
        AddFadeSet(sb, BreadCookedVisual, 1, 180);
        AddFadeSet(sb, BreadBurntVisual, 0, 140);
        AddFadeSet(sb, GlowSleep, 0, 220);
        AddFadeSet(sb, GlowCook, 0, 200);
        AddFadeSet(sb, GlowPop, 1, 240);
        AddFadeSet(sb, GlowBurnt, 0, 200);
        AddFadeSet(sb, LedSleep, 0, 120);
        AddFadeSet(sb, LedCook, 0, 120);
        AddFadeSet(sb, LedPop, 1, 150);
        AddFadeSet(sb, LedBurnt, 0, 120);
        AddFadeSet(sb, CoilGlowGroup, 0, 240);
        AddFadeSet(sb, SleepZzzGroup, 0, 120);
        AddFadeSet(sb, CookSteamGroup, 0, 160);
        AddFadeSet(sb, PopSparklesGroup, 1, 180);
        AddFadeSet(sb, BurntSmokeGroup, 0, 140);

        _transitionSb = sb;
        sb.Begin();

        FireClickBurst();
        StartAmbientLoop(ToasterState.Popped);
    }

    private void FireClickBurst()
    {
        _clickBurstSb?.Stop();
        var sb = new Storyboard();

        var op = new DoubleAnimationUsingKeyFrames();
        op.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(0), Value = 1.0 });
        op.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(360), Value = 0.0 });
        Storyboard.SetTarget(op, ClickBurstGroup);
        Storyboard.SetTargetProperty(op, "Opacity");
        sb.Children.Add(op);

        var sx = new DoubleAnimation { From = 0.35, To = 1.38, Duration = TimeSpan.FromMilliseconds(360), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        Storyboard.SetTarget(sx, ClickBurstTransform);
        Storyboard.SetTargetProperty(sx, "ScaleX");
        sb.Children.Add(sx);

        var sy = new DoubleAnimation { From = 0.35, To = 1.38, Duration = TimeSpan.FromMilliseconds(360), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        Storyboard.SetTarget(sy, ClickBurstTransform);
        Storyboard.SetTargetProperty(sy, "ScaleY");
        sb.Children.Add(sy);

        _clickBurstSb = sb;
        sb.Begin();
    }

    private void TransitionToBurnt()
    {
        _visualState = ToasterState.Burnt;
        var sb = new Storyboard();

        AddDoubleAnim(sb, LeverTransform, "TranslateY", 0, 190, new CubicEase { EasingMode = EasingMode.EaseOut });
        AddDoubleAnim(sb, BreadStateTransform, "TranslateY", 5, 360, new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 });
        AddDoubleAnim(sb, BreadStateTransform, "Rotation", -7, 360, new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.4 });
        AddDoubleAnim(sb, BreadStateTransform, "ScaleX", 1, 200);
        AddDoubleAnim(sb, BreadStateTransform, "ScaleY", 1, 200);
        AddDoubleAnim(sb, ToasterBodyTransform, "TranslateY", 0, 120);

        // Quick horizontal fail-shake
        var shake = new DoubleAnimationUsingKeyFrames();
        shake.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(55), Value = -3.2 });
        shake.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(115), Value = 3.2 });
        shake.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(175), Value = -2.2 });
        shake.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(235), Value = 1.2 });
        shake.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(300), Value = 0 });
        Storyboard.SetTarget(shake, ToasterBodyTransform);
        Storyboard.SetTargetProperty(shake, "TranslateX");
        sb.Children.Add(shake);

        AddFadeSet(sb, BreadSleepingVisual, 0, 150);
        AddFadeSet(sb, BreadCookedVisual, 0, 150);
        AddFadeSet(sb, BreadBurntVisual, 1, 200);
        AddFadeSet(sb, GlowSleep, 0, 220);
        AddFadeSet(sb, GlowCook, 0, 200);
        AddFadeSet(sb, GlowPop, 0, 200);
        AddFadeSet(sb, GlowBurnt, 1, 260);
        AddFadeSet(sb, LedSleep, 0, 140);
        AddFadeSet(sb, LedCook, 0, 140);
        AddFadeSet(sb, LedPop, 0, 140);
        AddFadeSet(sb, LedBurnt, 1, 160);
        AddFadeSet(sb, CoilGlowGroup, 0, 200);
        AddFadeSet(sb, SleepZzzGroup, 0, 140);
        AddFadeSet(sb, CookSteamGroup, 0, 160);
        AddFadeSet(sb, PopSparklesGroup, 0, 140);
        AddFadeSet(sb, BurntSmokeGroup, 1, 220);

        _transitionSb = sb;
        sb.Begin();
        StartAmbientLoop(ToasterState.Burnt);
    }

    private void StartAmbientLoop(ToasterState state)
    {
        _ambientSb?.Stop();
        var sb = new Storyboard { RepeatBehavior = RepeatBehavior.Forever };

        switch (state)
        {
            case ToasterState.Sleeping:
                // Gentle breathing
                var breathe = new DoubleAnimation
                {
                    From = 0,
                    To = 2.6,
                    Duration = TimeSpan.FromMilliseconds(1500),
                    AutoReverse = true,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                };
                Storyboard.SetTarget(breathe, BreadAmbientTransform);
                Storyboard.SetTargetProperty(breathe, "TranslateY");
                sb.Children.Add(breathe);

                // 3 staggered floating Zzz
                AddZzzLoop(sb, Zzz1, Zzz1Transform, 0, 2400);
                AddZzzLoop(sb, Zzz2, Zzz2Transform, 750, 2400);
                AddZzzLoop(sb, Zzz3, Zzz3Transform, 1500, 2400);
                break;

            case ToasterState.Cooking:
                // Glowing coil pulse
                var coilPulse = new DoubleAnimation
                {
                    From = 0.45,
                    To = 1.0,
                    Duration = TimeSpan.FromMilliseconds(520),
                    AutoReverse = true,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                };
                Storyboard.SetTarget(coilPulse, CoilGlowGroup);
                Storyboard.SetTargetProperty(coilPulse, "Opacity");
                sb.Children.Add(coilPulse);

                // Subtle gentle sizzle rumble
                var rumble = new DoubleAnimation
                {
                    From = 0,
                    To = -1.0,
                    Duration = TimeSpan.FromMilliseconds(140),
                    AutoReverse = true
                };
                Storyboard.SetTarget(rumble, ToasterBodyTransform);
                Storyboard.SetTargetProperty(rumble, "TranslateY");
                sb.Children.Add(rumble);

                // 3 rising steam wisps
                AddSteamLoop(sb, Steam1, Steam1Transform, 0, 1300);
                AddSteamLoop(sb, Steam2, Steam2Transform, 420, 1300);
                AddSteamLoop(sb, Steam3, Steam3Transform, 840, 1300);
                break;

            case ToasterState.Popped:
                // Joyful gentle hover
                var bob = new DoubleAnimation
                {
                    From = 0,
                    To = -2.4,
                    Duration = TimeSpan.FromMilliseconds(1150),
                    AutoReverse = true,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                };
                Storyboard.SetTarget(bob, BreadAmbientTransform);
                Storyboard.SetTargetProperty(bob, "TranslateY");
                sb.Children.Add(bob);

                // Twinkling sparkles
                AddTwinkleLoop(sb, Sparkle1, Sparkle1Transform, 0, 1400);
                AddTwinkleLoop(sb, Sparkle2, Sparkle2Transform, 450, 1400);
                AddTwinkleLoop(sb, Sparkle3, Sparkle3Transform, 900, 1400);
                break;

            case ToasterState.Burnt:
                // Rising curling smoke puffs
                AddSmokeLoop(sb, Smoke1, Smoke1Transform, 0, 2200, -4);
                AddSmokeLoop(sb, Smoke2, Smoke2Transform, 700, 2200, 3);
                AddSmokeLoop(sb, Smoke3, Smoke3Transform, 1400, 2200, 6);
                break;
        }

        _ambientSb = sb;
        sb.Begin();
    }

    private static void AddDoubleAnim(Storyboard sb, DependencyObject target, string prop, double to, int durationMs, EasingFunctionBase? ease = null)
    {
        var anim = new DoubleAnimation
        {
            To = to,
            Duration = TimeSpan.FromMilliseconds(durationMs),
            EasingFunction = ease
        };
        Storyboard.SetTarget(anim, target);
        Storyboard.SetTargetProperty(anim, prop);
        sb.Children.Add(anim);
    }

    private static void AddFadeSet(Storyboard sb, UIElement target, double to, int durationMs)
    {
        var anim = new DoubleAnimation
        {
            To = to,
            Duration = TimeSpan.FromMilliseconds(durationMs),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(anim, target);
        Storyboard.SetTargetProperty(anim, "Opacity");
        sb.Children.Add(anim);
    }

    private static void AddZzzLoop(Storyboard sb, UIElement el, CompositeTransform tf, int beginMs, int cycleMs)
    {
        var op = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(beginMs), Duration = TimeSpan.FromMilliseconds(cycleMs), RepeatBehavior = RepeatBehavior.Forever };
        op.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(0), Value = 0 });
        op.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(450), Value = 0.92 });
        op.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(1650), Value = 0.72 });
        op.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(cycleMs), Value = 0 });
        Storyboard.SetTarget(op, el);
        Storyboard.SetTargetProperty(op, "Opacity");
        sb.Children.Add(op);

        var ty = new DoubleAnimation { BeginTime = TimeSpan.FromMilliseconds(beginMs), From = 4, To = -14, Duration = TimeSpan.FromMilliseconds(cycleMs), RepeatBehavior = RepeatBehavior.Forever };
        Storyboard.SetTarget(ty, tf);
        Storyboard.SetTargetProperty(ty, "TranslateY");
        sb.Children.Add(ty);

        var tx = new DoubleAnimation { BeginTime = TimeSpan.FromMilliseconds(beginMs), From = -2, To = 6, Duration = TimeSpan.FromMilliseconds(cycleMs), RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
        Storyboard.SetTarget(tx, tf);
        Storyboard.SetTargetProperty(tx, "TranslateX");
        sb.Children.Add(tx);
    }

    private static void AddSteamLoop(Storyboard sb, UIElement el, CompositeTransform tf, int beginMs, int cycleMs)
    {
        var op = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(beginMs), Duration = TimeSpan.FromMilliseconds(cycleMs), RepeatBehavior = RepeatBehavior.Forever };
        op.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(0), Value = 0 });
        op.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(320), Value = 0.85 });
        op.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(cycleMs), Value = 0 });
        Storyboard.SetTarget(op, el);
        Storyboard.SetTargetProperty(op, "Opacity");
        sb.Children.Add(op);

        var ty = new DoubleAnimation { BeginTime = TimeSpan.FromMilliseconds(beginMs), From = 6, To = -16, Duration = TimeSpan.FromMilliseconds(cycleMs), RepeatBehavior = RepeatBehavior.Forever };
        Storyboard.SetTarget(ty, tf);
        Storyboard.SetTargetProperty(ty, "TranslateY");
        sb.Children.Add(ty);
    }

    private static void AddTwinkleLoop(Storyboard sb, UIElement el, CompositeTransform tf, int beginMs, int cycleMs)
    {
        var op = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(beginMs), Duration = TimeSpan.FromMilliseconds(cycleMs), RepeatBehavior = RepeatBehavior.Forever };
        op.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(0), Value = 0.15 });
        op.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(cycleMs / 2), Value = 1.0 });
        op.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(cycleMs), Value = 0.15 });
        Storyboard.SetTarget(op, el);
        Storyboard.SetTargetProperty(op, "Opacity");
        sb.Children.Add(op);

        var sx = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(beginMs), Duration = TimeSpan.FromMilliseconds(cycleMs), RepeatBehavior = RepeatBehavior.Forever };
        sx.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(0), Value = 0.55 });
        sx.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(cycleMs / 2), Value = 1.15 });
        sx.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(cycleMs), Value = 0.55 });
        Storyboard.SetTarget(sx, tf);
        Storyboard.SetTargetProperty(sx, "ScaleX");
        sb.Children.Add(sx);

        var sy = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(beginMs), Duration = TimeSpan.FromMilliseconds(cycleMs), RepeatBehavior = RepeatBehavior.Forever };
        sy.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(0), Value = 0.55 });
        sy.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(cycleMs / 2), Value = 1.15 });
        sy.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(cycleMs), Value = 0.55 });
        Storyboard.SetTarget(sy, tf);
        Storyboard.SetTargetProperty(sy, "ScaleY");
        sb.Children.Add(sy);
    }

    private static void AddSmokeLoop(Storyboard sb, UIElement el, CompositeTransform tf, int beginMs, int cycleMs, double driftX)
    {
        var op = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromMilliseconds(beginMs), Duration = TimeSpan.FromMilliseconds(cycleMs), RepeatBehavior = RepeatBehavior.Forever };
        op.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(0), Value = 0 });
        op.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(450), Value = 0.72 });
        op.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = TimeSpan.FromMilliseconds(cycleMs), Value = 0 });
        Storyboard.SetTarget(op, el);
        Storyboard.SetTargetProperty(op, "Opacity");
        sb.Children.Add(op);

        var ty = new DoubleAnimation { BeginTime = TimeSpan.FromMilliseconds(beginMs), From = 4, To = -22, Duration = TimeSpan.FromMilliseconds(cycleMs), RepeatBehavior = RepeatBehavior.Forever };
        Storyboard.SetTarget(ty, tf);
        Storyboard.SetTargetProperty(ty, "TranslateY");
        sb.Children.Add(ty);

        var tx = new DoubleAnimation { BeginTime = TimeSpan.FromMilliseconds(beginMs), From = 0, To = driftX, Duration = TimeSpan.FromMilliseconds(cycleMs), RepeatBehavior = RepeatBehavior.Forever };
        Storyboard.SetTarget(tx, tf);
        Storyboard.SetTargetProperty(tx, "TranslateX");
        sb.Children.Add(tx);

        var sx = new DoubleAnimation { BeginTime = TimeSpan.FromMilliseconds(beginMs), From = 0.65, To = 1.38, Duration = TimeSpan.FromMilliseconds(cycleMs), RepeatBehavior = RepeatBehavior.Forever };
        Storyboard.SetTarget(sx, tf);
        Storyboard.SetTargetProperty(sx, "ScaleX");
        sb.Children.Add(sx);

        var sy = new DoubleAnimation { BeginTime = TimeSpan.FromMilliseconds(beginMs), From = 0.65, To = 1.38, Duration = TimeSpan.FromMilliseconds(cycleMs), RepeatBehavior = RepeatBehavior.Forever };
        Storyboard.SetTarget(sy, tf);
        Storyboard.SetTargetProperty(sy, "ScaleY");
        sb.Children.Add(sy);
    }
}
