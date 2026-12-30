using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace PS5DebugToast.Desktop.Controls;

public enum DesktopToasterState
{
    Sleeping,
    Cooking,
    Popped,
    Burnt
}

public sealed partial class ToasterMascotControl : UserControl
{
    public static readonly StyledProperty<DesktopToasterState> StateProperty =
        AvaloniaProperty.Register<ToasterMascotControl, DesktopToasterState>(nameof(State), DesktopToasterState.Sleeping);

    public static readonly StyledProperty<int> PopNonceProperty =
        AvaloniaProperty.Register<ToasterMascotControl, int>(nameof(PopNonce), 0);

    public static readonly StyledProperty<bool> ReduceMotionProperty =
        AvaloniaProperty.Register<ToasterMascotControl, bool>(nameof(ReduceMotion), false);

    public DesktopToasterState State
    {
        get => GetValue(StateProperty);
        set => SetValue(StateProperty, value);
    }

    public int PopNonce
    {
        get => GetValue(PopNonceProperty);
        set => SetValue(PopNonceProperty, value);
    }

    public bool ReduceMotion
    {
        get => GetValue(ReduceMotionProperty);
        set => SetValue(ReduceMotionProperty, value);
    }

    // Explicit GPU transform objects
    private readonly ScaleTransform _breadScale = new(1, 1);
    private readonly RotateTransform _breadRotate = new(0);
    private readonly TranslateTransform _breadStateTrans = new(0, 20);
    private readonly TranslateTransform _breadAmbientTrans = new(0, 0);
    private readonly TranslateTransform _bodyTrans = new(0, 0);
    private readonly TranslateTransform _leverTrans = new(0, 0);
    private readonly ScaleTransform _burstScale = new(0.4, 0.4);

    private readonly TranslateTransform _zzz1Trans = new();
    private readonly TranslateTransform _zzz2Trans = new();
    private readonly TranslateTransform _zzz3Trans = new();
    private readonly TranslateTransform _steam1Trans = new();
    private readonly TranslateTransform _steam2Trans = new();
    private readonly TranslateTransform _steam3Trans = new();
    private readonly ScaleTransform _sp1Scale = new(1, 1);
    private readonly ScaleTransform _sp2Scale = new(1, 1);
    private readonly ScaleTransform _sp3Scale = new(1, 1);
    private readonly TranslateTransform _sm1Trans = new();
    private readonly ScaleTransform _sm1Scale = new(1, 1);
    private readonly TranslateTransform _sm2Trans = new();
    private readonly ScaleTransform _sm2Scale = new(1, 1);
    private readonly TranslateTransform _sm3Trans = new();
    private readonly ScaleTransform _sm3Scale = new(1, 1);

    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private DesktopToasterState _visualState = DesktopToasterState.Sleeping;
    private DesktopToasterState _fromState = DesktopToasterState.Sleeping;
    private double _stateStartSec;
    private double _burstStartSec = -10;
    private double _fromBreadY = 20;
    private double _fromBreadRot;
    private double _fromLeverY;
    private bool _isAttached;
    private bool _isPreviewing;
    private double _previewStartSec;
    private bool _previewPopped;

    public ToasterMascotControl()
    {
        InitializeComponent();

        // Clip bread cleanly at the toaster slot rim
        BreadClipCanvas.Clip = new RectangleGeometry(new Rect(0, 0, 160, 67));

        // Configure explicit transform origins & groups
        BreadStateGroup.RenderTransformOrigin = new RelativePoint(75, 66, RelativeUnit.Absolute);
        BreadStateGroup.RenderTransform = new TransformGroup
        {
            Children = { _breadScale, _breadRotate, _breadStateTrans }
        };
        BreadAmbientGroup.RenderTransform = _breadAmbientTrans;
        ToasterBodyGroup.RenderTransform = _bodyTrans;
        LeverGroup.RenderTransform = _leverTrans;

        ClickBurstGroup.RenderTransformOrigin = new RelativePoint(137, 77, RelativeUnit.Absolute);
        ClickBurstGroup.RenderTransform = _burstScale;

        Zzz1.RenderTransformOrigin = new RelativePoint(106.5, 41.5, RelativeUnit.Absolute);
        Zzz1.RenderTransform = _zzz1Trans;
        Zzz2.RenderTransformOrigin = new RelativePoint(115.5, 32, RelativeUnit.Absolute);
        Zzz2.RenderTransform = _zzz2Trans;
        Zzz3.RenderTransformOrigin = new RelativePoint(127.5, 21, RelativeUnit.Absolute);
        Zzz3.RenderTransform = _zzz3Trans;

        Steam1.RenderTransform = _steam1Trans;
        Steam2.RenderTransform = _steam2Trans;
        Steam3.RenderTransform = _steam3Trans;

        Sparkle1.RenderTransformOrigin = new RelativePoint(32, 29, RelativeUnit.Absolute);
        Sparkle1.RenderTransform = _sp1Scale;
        Sparkle2.RenderTransformOrigin = new RelativePoint(118, 24.3, RelativeUnit.Absolute);
        Sparkle2.RenderTransform = _sp2Scale;
        Sparkle3.RenderTransformOrigin = new RelativePoint(103, 13, RelativeUnit.Absolute);
        Sparkle3.RenderTransform = _sp3Scale;

        Smoke1.RenderTransformOrigin = new RelativePoint(55, 26, RelativeUnit.Absolute);
        Smoke1.RenderTransform = new TransformGroup { Children = { _sm1Scale, _sm1Trans } };
        Smoke2.RenderTransformOrigin = new RelativePoint(76, 21, RelativeUnit.Absolute);
        Smoke2.RenderTransform = new TransformGroup { Children = { _sm2Scale, _sm2Trans } };
        Smoke3.RenderTransformOrigin = new RelativePoint(95, 27, RelativeUnit.Absolute);
        Smoke3.RenderTransform = new TransformGroup { Children = { _sm3Scale, _sm3Trans } };

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _timer.Tick += OnTick;

        PointerPressed += OnMascotPressed;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _isAttached = true;
        _visualState = State;
        SnapToState(State);
        if (!ReduceMotion)
        {
            _timer.Start();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _isAttached = false;
        _isPreviewing = false;
        _timer.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (!_isAttached) return;

        if (change.Property == StateProperty)
        {
            _isPreviewing = false;
            var next = change.GetNewValue<DesktopToasterState>();
            TransitionTo(next);
        }
        else if (change.Property == PopNonceProperty)
        {
            if (!_isPreviewing && !ReduceMotion && State == DesktopToasterState.Popped)
            {
                _fromBreadY = Math.Max(_breadStateTrans.Y, 24);
                _fromBreadRot = _breadRotate.Angle;
                _fromLeverY = 20;
                _fromState = DesktopToasterState.Cooking;
                _visualState = DesktopToasterState.Popped;
                _stateStartSec = _clock.Elapsed.TotalSeconds;
                _burstStartSec = _stateStartSec;
            }
        }
        else if (change.Property == ReduceMotionProperty)
        {
            _isPreviewing = false;
            if (ReduceMotion)
            {
                _timer.Stop();
                _visualState = State;
                SnapToState(State);
            }
            else
            {
                _timer.Start();
            }
        }
    }

    private void OnMascotPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!_isAttached || ReduceMotion || _isPreviewing) return;
        _isPreviewing = true;
        _previewPopped = false;
        _previewStartSec = _clock.Elapsed.TotalSeconds;
        TransitionTo(DesktopToasterState.Cooking);
    }

    private void TransitionTo(DesktopToasterState next)
    {
        if (ReduceMotion)
        {
            _visualState = next;
            SnapToState(next);
            return;
        }
        _fromState = _visualState;
        _fromBreadY = _breadStateTrans.Y;
        _fromBreadRot = _breadRotate.Angle;
        _fromLeverY = _leverTrans.Y;
        _visualState = next;
        _stateStartSec = _clock.Elapsed.TotalSeconds;
        if (next == DesktopToasterState.Popped)
        {
            _burstStartSec = _stateStartSec;
        }
        if (!_timer.IsEnabled && _isAttached)
        {
            _timer.Start();
        }
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (!_isAttached || ReduceMotion) return;

        double now = _clock.Elapsed.TotalSeconds;
        if (_isPreviewing)
        {
            double pe = now - _previewStartSec;
            if (!_previewPopped && pe >= 0.85)
            {
                _previewPopped = true;
                TransitionTo(DesktopToasterState.Popped);
            }
            else if (pe >= 2.45)
            {
                _isPreviewing = false;
                TransitionTo(State);
            }
        }

        double t = now - _stateStartSec;
        ApplyGroupOpacityBlend(t);

        switch (_visualState)
        {
            case DesktopToasterState.Sleeping:
            {
                double k = EaseInOutCubic(Clamp01(t / 0.42));
                _breadStateTrans.Y = Lerp(_fromBreadY, 20, k);
                _breadRotate.Angle = Lerp(_fromBreadRot, 0, k);
                _breadScale.ScaleX = 1;
                _breadScale.ScaleY = 1;
                _leverTrans.Y = Lerp(_fromLeverY, 0, EaseOutCubic(Clamp01(t / 0.26)));
                _bodyTrans.X = 0;
                _bodyTrans.Y = 0;
                _breadAmbientTrans.Y = Math.Sin(now * 2.1) * 1.6 + 1.1;

                UpdateZzz(Zzz1, _zzz1Trans, now, 0.0);
                UpdateZzz(Zzz2, _zzz2Trans, now, 0.75);
                UpdateZzz(Zzz3, _zzz3Trans, now, 1.50);
                break;
            }
            case DesktopToasterState.Cooking:
            {
                double kBread = EaseInCubic(Clamp01(t / 0.30));
                double kLever = EaseInOutCubic(Clamp01(t / 0.24));
                _breadStateTrans.Y = Lerp(_fromBreadY, 38, kBread);
                _breadRotate.Angle = Lerp(_fromBreadRot, 0, kBread);
                _breadScale.ScaleX = 1;
                _breadScale.ScaleY = 1;
                _leverTrans.Y = Lerp(_fromLeverY, 22, kLever);
                _bodyTrans.X = 0;
                _bodyTrans.Y = t < 0.32 ? Math.Sin(t / 0.32 * Math.PI) * 2.0 : Math.Sin(now * 22.0) * 0.65;
                _breadAmbientTrans.Y = 0;

                CoilGlowGroup.Opacity = Clamp01(t / 0.26) * (0.68 + 0.32 * Math.Sin(now * 6.0));
                UpdateSteam(Steam1, _steam1Trans, now, 0.0);
                UpdateSteam(Steam2, _steam2Trans, now, 0.42);
                UpdateSteam(Steam3, _steam3Trans, now, 0.84);
                break;
            }
            case DesktopToasterState.Popped:
            {
                double kBread = EaseOutBack(Clamp01(t / 0.48), 1.9);
                double kLever = EaseOutBack(Clamp01(t / 0.22), 1.6);
                _breadStateTrans.Y = Lerp(_fromBreadY, 0, kBread);
                _breadRotate.Angle = Lerp(_fromBreadRot, 0, Clamp01(t / 0.26));
                _leverTrans.Y = Lerp(_fromLeverY, 0, kLever);

                if (t < 0.36)
                {
                    double p = t / 0.36;
                    double squash = Math.Sin(p * Math.PI) * 0.07;
                    _breadScale.ScaleX = p < 0.5 ? 1 - squash : 1 + squash * 0.65;
                    _breadScale.ScaleY = p < 0.5 ? 1 + squash * 1.1 : 1 - squash * 0.55;
                }
                else
                {
                    _breadScale.ScaleX = 1;
                    _breadScale.ScaleY = 1;
                }

                _bodyTrans.X = 0;
                _bodyTrans.Y = t < 0.34 ? -Math.Sin(t / 0.34 * Math.PI * 1.5) * 2.4 * (1 - t / 0.34) : 0;
                _breadAmbientTrans.Y = t > 0.4 ? -Math.Sin((now - 0.4) * 2.7) * 1.8 - 0.8 : 0;

                UpdateSparkle(Sparkle1, _sp1Scale, now, 0.0);
                UpdateSparkle(Sparkle2, _sp2Scale, now, 0.45);
                UpdateSparkle(Sparkle3, _sp3Scale, now, 0.90);
                break;
            }
            case DesktopToasterState.Burnt:
            {
                double kBread = EaseOutBack(Clamp01(t / 0.36), 1.2);
                _breadStateTrans.Y = Lerp(_fromBreadY, 5, kBread);
                _breadRotate.Angle = Lerp(_fromBreadRot, -7, kBread);
                _breadScale.ScaleX = 1;
                _breadScale.ScaleY = 1;
                _leverTrans.Y = Lerp(_fromLeverY, 0, EaseOutCubic(Clamp01(t / 0.19)));
                _bodyTrans.X = t < 0.32 ? Math.Sin(t * 52.0) * 3.0 * (1 - t / 0.32) : 0;
                _bodyTrans.Y = 0;
                _breadAmbientTrans.Y = 0;

                UpdateSmoke(Smoke1, _sm1Trans, _sm1Scale, now, 0.0, -4);
                UpdateSmoke(Smoke2, _sm2Trans, _sm2Scale, now, 0.7, 3);
                UpdateSmoke(Smoke3, _sm3Trans, _sm3Scale, now, 1.4, 6);
                break;
            }
        }

        // Radiating lever click burst
        double bt = now - _burstStartSec;
        if (bt >= 0 && bt <= 0.36)
        {
            double bp = EaseOutCubic(bt / 0.36);
            ClickBurstGroup.Opacity = 1.0 - bp;
            double s = 0.35 + bp * 1.03;
            _burstScale.ScaleX = s;
            _burstScale.ScaleY = s;
        }
        else
        {
            ClickBurstGroup.Opacity = 0;
        }
    }

    private void ApplyGroupOpacityBlend(double t)
    {
        double k = EaseOutCubic(Clamp01(t / 0.24));
        BreadSleepingVisual.Opacity = Lerp(BreadSleepingVisual.Opacity, _visualState == DesktopToasterState.Sleeping ? 1 : 0, k);
        BreadCookedVisual.Opacity = Lerp(BreadCookedVisual.Opacity, _visualState == DesktopToasterState.Popped ? 1 : 0, k);
        BreadBurntVisual.Opacity = Lerp(BreadBurntVisual.Opacity, _visualState == DesktopToasterState.Burnt ? 1 : 0, k);

        GlowSleep.Opacity = Lerp(GlowSleep.Opacity, _visualState == DesktopToasterState.Sleeping ? 1 : 0, k);
        GlowCook.Opacity = Lerp(GlowCook.Opacity, _visualState == DesktopToasterState.Cooking ? 1 : 0, k);
        GlowPop.Opacity = Lerp(GlowPop.Opacity, _visualState == DesktopToasterState.Popped ? 1 : 0, k);
        GlowBurnt.Opacity = Lerp(GlowBurnt.Opacity, _visualState == DesktopToasterState.Burnt ? 1 : 0, k);

        LedSleep.Opacity = _visualState == DesktopToasterState.Sleeping ? 0.95 : 0;
        LedCook.Opacity = _visualState == DesktopToasterState.Cooking ? 0.95 : 0;
        LedPop.Opacity = _visualState == DesktopToasterState.Popped ? 0.95 : 0;
        LedBurnt.Opacity = _visualState == DesktopToasterState.Burnt ? 0.95 : 0;

        if (_visualState != DesktopToasterState.Cooking)
        {
            CoilGlowGroup.Opacity = Lerp(CoilGlowGroup.Opacity, 0, k);
        }
        SleepZzzGroup.Opacity = _visualState == DesktopToasterState.Sleeping ? 1 : 0;
        CookSteamGroup.Opacity = _visualState == DesktopToasterState.Cooking ? 1 : 0;
        PopSparklesGroup.Opacity = _visualState == DesktopToasterState.Popped ? 1 : 0;
        BurntSmokeGroup.Opacity = _visualState == DesktopToasterState.Burnt ? 1 : 0;
    }

    private void SnapToState(DesktopToasterState state)
    {
        _breadScale.ScaleX = 1;
        _breadScale.ScaleY = 1;
        _breadAmbientTrans.X = 0;
        _breadAmbientTrans.Y = 0;
        _bodyTrans.X = 0;
        _bodyTrans.Y = 0;
        ClickBurstGroup.Opacity = 0;

        BreadSleepingVisual.Opacity = state == DesktopToasterState.Sleeping ? 1 : 0;
        BreadCookedVisual.Opacity = state == DesktopToasterState.Popped ? 1 : 0;
        BreadBurntVisual.Opacity = state == DesktopToasterState.Burnt ? 1 : 0;

        GlowSleep.Opacity = state == DesktopToasterState.Sleeping ? 1 : 0;
        GlowCook.Opacity = state == DesktopToasterState.Cooking ? 1 : 0;
        GlowPop.Opacity = state == DesktopToasterState.Popped ? 1 : 0;
        GlowBurnt.Opacity = state == DesktopToasterState.Burnt ? 1 : 0;

        LedSleep.Opacity = state == DesktopToasterState.Sleeping ? 0.95 : 0;
        LedCook.Opacity = state == DesktopToasterState.Cooking ? 0.95 : 0;
        LedPop.Opacity = state == DesktopToasterState.Popped ? 0.95 : 0;
        LedBurnt.Opacity = state == DesktopToasterState.Burnt ? 0.95 : 0;

        CoilGlowGroup.Opacity = state == DesktopToasterState.Cooking ? 0.9 : 0;
        SleepZzzGroup.Opacity = state == DesktopToasterState.Sleeping ? 1 : 0;
        CookSteamGroup.Opacity = state == DesktopToasterState.Cooking ? 1 : 0;
        PopSparklesGroup.Opacity = state == DesktopToasterState.Popped ? 1 : 0;
        BurntSmokeGroup.Opacity = state == DesktopToasterState.Burnt ? 1 : 0;

        // Provide static readable particle hints for ReduceMotion / initial dump-ui frames
        Zzz1.Opacity = 0.6; Zzz2.Opacity = 0.8; Zzz3.Opacity = 0.9;
        Steam1.Opacity = 0.7; Steam2.Opacity = 0.85; Steam3.Opacity = 0.7;
        Sparkle1.Opacity = 0.9; Sparkle2.Opacity = 0.95; Sparkle3.Opacity = 0.85;
        Smoke1.Opacity = 0.65; Smoke2.Opacity = 0.75; Smoke3.Opacity = 0.6;

        switch (state)
        {
            case DesktopToasterState.Sleeping:
                _breadStateTrans.Y = 20;
                _breadRotate.Angle = 0;
                _leverTrans.Y = 0;
                break;
            case DesktopToasterState.Cooking:
                _breadStateTrans.Y = 38;
                _breadRotate.Angle = 0;
                _leverTrans.Y = 22;
                break;
            case DesktopToasterState.Popped:
                _breadStateTrans.Y = 0;
                _breadRotate.Angle = 0;
                _leverTrans.Y = 0;
                break;
            case DesktopToasterState.Burnt:
                _breadStateTrans.Y = 5;
                _breadRotate.Angle = -7;
                _leverTrans.Y = 0;
                break;
        }
    }

    private static void UpdateZzz(Control el, TranslateTransform tf, double now, double offset)
    {
        double p = ((now + offset) % 2.4) / 2.4;
        el.Opacity = p < 0.2 ? p / 0.2 * 0.92 : (p < 0.7 ? 0.92 - (p - 0.2) * 0.4 : (1 - p) / 0.3 * 0.72);
        tf.Y = Lerp(4, -14, p);
        tf.X = Lerp(-2, 6, p);
    }

    private static void UpdateSteam(Control el, TranslateTransform tf, double now, double offset)
    {
        double p = ((now + offset) % 1.3) / 1.3;
        el.Opacity = p < 0.25 ? p / 0.25 * 0.85 : (1 - p) / 0.75 * 0.85;
        tf.Y = Lerp(6, -16, p);
    }

    private static void UpdateSparkle(Control el, ScaleTransform st, double now, double offset)
    {
        double p = Math.Sin((now + offset) * Math.PI * 1.4) * 0.5 + 0.5;
        el.Opacity = 0.2 + p * 0.8;
        double s = 0.6 + p * 0.55;
        st.ScaleX = s;
        st.ScaleY = s;
    }

    private static void UpdateSmoke(Control el, TranslateTransform tf, ScaleTransform st, double now, double offset, double driftX)
    {
        double p = ((now + offset) % 2.2) / 2.2;
        el.Opacity = p < 0.2 ? p / 0.2 * 0.72 : (1 - p) / 0.8 * 0.72;
        tf.Y = Lerp(4, -22, p);
        tf.X = Lerp(0, driftX, p);
        double s = Lerp(0.65, 1.38, p);
        st.ScaleX = s;
        st.ScaleY = s;
    }

    private static double Clamp01(double v) => v < 0 ? 0 : (v > 1 ? 1 : v);
    private static double Lerp(double a, double b, double t) => a + (b - a) * t;
    private static double EaseOutCubic(double t) => 1 - Math.Pow(1 - t, 3);
    private static double EaseInCubic(double t) => t * t * t;
    private static double EaseInOutCubic(double t) => t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
    private static double EaseOutBack(double t, double s)
    {
        double u = t - 1;
        return 1 + (s + 1) * u * u * u + s * u * u;
    }
}
