using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using SystemColors = System.Windows.SystemColors;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using CycleArc.Codex;
using CycleArc.Providers.Cursor;
using CycleArc.Providers.Usage;

namespace CycleArc.UI;

/// <summary>
/// One account inside the floating widget: identity, a small usage ring for the represented
/// period, and the provider's compact period summary. Built once and rebound in
/// place, so a new sample repaints text instead of recreating the window.
/// </summary>
public sealed class WidgetAccountModuleView : Border
{
    private static readonly DependencyProperty HighContrastProperty = DependencyProperty.Register(
        "IsHighContrast", typeof(bool), typeof(WidgetAccountModuleView),
        new PropertyMetadata(false, (owner, _) => ((WidgetAccountModuleView)owner).ApplySurface()));
    // What the ring draws. A new sample moves it there, so a drop is seen and not only read.
    private static readonly DependencyProperty RingPercentProperty = DependencyProperty.Register(
        "RingPercent", typeof(double), typeof(WidgetAccountModuleView),
        new PropertyMetadata(0d, (owner, _) => ((WidgetAccountModuleView)owner).DrawRing()));
    internal static readonly TimeSpan ValueTime = TimeSpan.FromSeconds(0.4);
    private static readonly TimeSpan SelectTime = TimeSpan.FromSeconds(0.2);
    private string? _spacePressedProfile;
    public event Action? DetailsRequested;
    // The name and two period lines share the ring's vertical extent.
    internal const double RingDiameter = 64;
    private const double RingStroke = 6;
    private const double RingValueSize = 15;
    private const double RingRadius = (RingDiameter - RingStroke) / 2;
    private const double RingCenter = RingDiameter / 2;

    private readonly UsageProviderBadge _badge = new() { Quiet = true };
    private readonly DockPanel _identity = new() { LastChildFill = true };
    private readonly Ellipse _ringTrack = new() { Width = RingDiameter, Height = RingDiameter, StrokeThickness = RingStroke };
    private readonly Ellipse _ringFull = new() { Width = RingDiameter, Height = RingDiameter, StrokeThickness = RingStroke, Visibility = Visibility.Collapsed };
    private readonly Path _ringArc = new() { StrokeThickness = RingStroke, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Visibility = Visibility.Collapsed };
    private readonly PathFigure _ringFigure = new() { IsClosed = false };
    private readonly ArcSegment _ringSegment = new() { SweepDirection = SweepDirection.Clockwise };
    private readonly StackPanel _periodPanel = new() { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 5, 0, 0) };
    // Name and limits: together as tall as the ring with two limits, and starting level without.
    private readonly StackPanel _text = new() { Margin = new Thickness(TextGap, 3, 0, 0) };
    private readonly Grid _content = new() { VerticalAlignment = VerticalAlignment.Top };
    private readonly Grid _ringHost = new() { Width = RingDiameter, Height = RingDiameter, VerticalAlignment = VerticalAlignment.Top };
    private readonly RotateTransform _statusRotation = new();
    // Drawn behind the ring and never hit: it only spreads when the account becomes more urgent.
    private readonly Ellipse _ping = new()
    {
        Width = RingDiameter, Height = RingDiameter, StrokeThickness = 2, Opacity = 0, IsHitTestVisible = false,
        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        RenderTransformOrigin = new System.Windows.Point(0.5, 0.5)
    };
    private readonly ScaleTransform _pingScale = new();
    private WidgetMiniModel? _urgency;
    private (bool Selected, bool Hover, bool Focused, bool HighContrast) _surface;
    private int _fade;
    private bool _fading;
    internal bool IsPinging { get; private set; }
    private AnimationClock? _statusClock;

    // Selection is one quietly lifted surface, like the popup's account switcher.
    private const double TextGap = 10;
    private static readonly Thickness SurfacePadding = new(10, 9, 11, 9);

    public TextBlock NameText { get; } = new()
    {
        FontSize = 13, LineHeight = 18, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis,
        TextWrapping = TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Center
    };

    public TextBlock RingValueText { get; } = new()
    {
        FontSize = RingValueSize, FontWeight = FontWeights.Bold,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
    };

    public TextBlock RingUsedLabel { get; } = new()
    {
        FontSize = 8.5, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center
    };

    public TextBlock RingTargetText { get; } = new()
    {
        FontSize = 10.5, LineHeight = 13, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        TextWrapping = TextWrapping.NoWrap, TextAlignment = TextAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Center, Visibility = Visibility.Collapsed
    };

    public TextBlock StatusText { get; } = new()
    {
        FontSize = 10.5, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap,
        LineHeight = 14, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        Visibility = Visibility.Collapsed
    };

    public TextBlock StatusAgeText { get; } = new()
    {
        FontSize = 10.5, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap,
        LineHeight = 14, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        Margin = new Thickness(0, 2, 0, 0), Visibility = Visibility.Collapsed
    };
    // Status belongs to the existing identity line. Its tooltip can grow independently
    // of the widget; there is no footer or reserved vertical space in a healthy module.
    public Grid StatusArea { get; } = new()
    {
        Width = 14, Height = 14, Margin = new Thickness(4, 0, 0, 0),
        VerticalAlignment = VerticalAlignment.Center, Background = System.Windows.Media.Brushes.Transparent,
        Visibility = Visibility.Collapsed
    };
    public System.Windows.Controls.ToolTip StatusTooltip { get; } = new() { MaxWidth = 320 };
    public TextBlock StatusDetailText { get; } = new()
    {
        FontSize = 10.5, TextWrapping = TextWrapping.Wrap, MaxWidth = 292,
        Margin = new Thickness(0, 4, 0, 0)
    };
    public Path StatusWarningIcon { get; } = new()
    {
        Width = 12, Height = 12, Stretch = Stretch.Uniform, StrokeThickness = 1.35,
        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
        Data = Geometry.Parse("M6,1 L11,10 L1,10 Z M6,4 L6,6.5 M6,8 L6,8.3"),
        VerticalAlignment = VerticalAlignment.Center,
        Visibility = Visibility.Collapsed
    };
    public Path StatusActivityIcon { get; } = new()
    {
        Width = 12, Height = 12, Stretch = Stretch.Uniform, StrokeThickness = 1.5,
        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
        Data = Geometry.Parse("M6,1 A5,5 0 1 1 1,6"),
        RenderTransformOrigin = new System.Windows.Point(0.5, 0.5), Visibility = Visibility.Collapsed
    };
    public Path StatusInfoIcon { get; } = new()
    {
        Width = 12, Height = 12, Stretch = Stretch.Uniform, StrokeThickness = 1.35,
        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
        Data = Geometry.Parse("M6,1 A5,5 0 1 1 6,11 A5,5 0 1 1 6,1 M6,5 L6,8 M6,3 L6,3.2"),
        Visibility = Visibility.Collapsed
    };

    public UsageProviderBadge Badge => _badge;
    public string ProfileId { get; private set; } = "";
    public WidgetAccountModel? Model { get; private set; }

    /// The period lines currently shown. Cursor keeps its named allowance priority order.
    public IReadOnlyList<WidgetPeriodLineView> Periods { get; private set; } = [];

    public WidgetAccountModuleView()
    {
        Tag = "WidgetAccountModule";
        Width = WidgetGridLayout.ModuleWidth;
        // The border is always there and usually clear, so focus never moves the content.
        Padding = SurfacePadding;
        CornerRadius = new CornerRadius(14);
        BorderThickness = new Thickness(1);
        Focusable = true;
        // A press shows the account's details; the window turns this into the move cursor once
        // the press has become a drag.
        Cursor = System.Windows.Input.Cursors.Hand;
        KeyboardNavigation.SetIsTabStop(this, true);
        SetResourceReference(HighContrastProperty, SystemParameters.HighContrastKey);
        ApplySurface();

        NameText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        RingValueText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        RingUsedLabel.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        RingTargetText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        StatusAgeText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        StatusDetailText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        StatusWarningIcon.SetResourceReference(Shape.StrokeProperty, "StaleBrush");
        StatusActivityIcon.SetResourceReference(Shape.StrokeProperty, "AccentBrush");
        StatusInfoIcon.SetResourceReference(Shape.StrokeProperty, "MutedBrush");
        StatusActivityIcon.RenderTransform = _statusRotation;
        Loaded += (_, _) => UpdateStatusAnimation();
        // A hidden widget is not rebound, so its rotation stops here and resumes when shown.
        IsVisibleChanged += (_, _) => UpdateStatusAnimation();
        Unloaded += (_, _) =>
        {
            UpdateStatusAnimation();
            StatusTooltip.IsOpen = false;
        };
        _ringTrack.SetResourceReference(Shape.StrokeProperty, "SwitcherTrackBrush");

        _ringArc.Data = new PathGeometry { Figures = { _ringFigure } };
        _ringFigure.Segments.Add(_ringSegment);
        var ringCentre = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        ringCentre.Children.Add(RingTargetText);
        ringCentre.Children.Add(RingValueText);
        ringCentre.Children.Add(RingUsedLabel);
        _ringHost.Children.Add(_ringTrack);
        _ringHost.Children.Add(_ringArc);
        _ringHost.Children.Add(_ringFull);
        _ringHost.Children.Add(ringCentre);

        DockPanel.SetDock(_badge, Dock.Right);
        DockPanel.SetDock(StatusArea, Dock.Right);
        _badge.Margin = new Thickness(6, 0, 0, 0);
        _identity.Children.Add(_badge);
        _identity.Children.Add(StatusArea);
        _identity.Children.Add(NameText);

        // The ring beside the name and its limits; compact puts the name above the ring instead.
        var content = _content;
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (var row = 0; row < 3; row++) content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _ping.RenderTransform = _pingScale;
        foreach (var part in new UIElement[] { _ping, _ringHost, _text }) content.Children.Add(part);
        _text.Children.Add(_periodPanel);
        Grid.SetRow(_text, 1);
        Grid.SetColumn(_text, 1);
        Grid.SetRow(_ringHost, 1);
        Grid.SetRow(_ping, 1);
        Grid.SetColumnSpan(_identity, 2);
        Grid.SetRow(FinancialSummary, 2);
        Grid.SetColumnSpan(FinancialSummary, 2);
        Place(compact: false);

        FinancialSummary.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        content.Children.Add(FinancialSummary);
        StatusArea.Children.Add(StatusWarningIcon);
        StatusArea.Children.Add(StatusActivityIcon);
        StatusArea.Children.Add(StatusInfoIcon);
        var statusDetails = new StackPanel();
        statusDetails.Children.Add(StatusText);
        statusDetails.Children.Add(StatusAgeText);
        statusDetails.Children.Add(StatusDetailText);
        StatusTooltip.Content = statusDetails;
        StatusArea.ToolTip = StatusTooltip;
        ToolTipService.SetInitialShowDelay(StatusArea, 150);
        Child = content;
    }

    private void Place(bool compact)
    {
        (_identity.Parent as System.Windows.Controls.Panel)?.Children.Remove(_identity);
        if (compact) _content.Children.Add(_identity);
        else _text.Children.Insert(0, _identity);
        _identity.Margin = new Thickness(0, 0, 0, compact ? 7 : 0);
        foreach (var part in new FrameworkElement[] { _ringHost, _ping })
        {
            Grid.SetColumnSpan(part, compact ? 2 : 1);
            part.HorizontalAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        }
    }

    public bool IsSelected { get; private set; }

    /// <summary>
    /// Compact keeps the identity line and the ring and leaves the period lines, provider badge
    /// and summary to the detail popup; the ring's own label still names its period.
    /// </summary>
    public bool IsCompact { get; private set; }

    public void SetCompact(bool compact)
    {
        if (IsCompact == compact && Width > 0) return;
        IsCompact = compact;
        Width = compact ? WidgetGridLayout.CompactModuleWidth : WidgetGridLayout.ModuleWidth;
        _periodPanel.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        _badge.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        Place(compact);
        if (compact) FinancialSummary.Visibility = Visibility.Collapsed;
        if (Model is { } model) ApplyRing(model);
        InvalidateMeasure();
    }

    public TextBlock FinancialSummary { get; } = new()
    {
        FontSize = 10, TextTrimming = TextTrimming.CharacterEllipsis,
        Margin = new Thickness(0, 5, 0, 0), Visibility = Visibility.Collapsed
    };
    public void BindFinancialSummary(CodexQuotaSnapshot snapshot, bool money, bool resets, DateTimeOffset now)
    {
        var summary = Monitoring.WidgetFinancialSummary.Create(snapshot, money, resets, now);
        FinancialSummary.Text = summary.Text;
        FinancialSummary.ToolTip = summary.Tooltip;
        FinancialSummary.Visibility = summary.Text.Length == 0 || IsCompact ? Visibility.Collapsed : Visibility.Visible;
        System.Windows.Automation.AutomationProperties.SetName(FinancialSummary, summary.Text);
        InvalidateMeasure();
    }

    protected override void OnMouseEnter(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        ApplySurface();
    }

    protected override void OnMouseLeave(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        ApplySurface();
    }

    // Rest is the widget ground; hover and selected each lift it one small step. The border is
    // for the keyboard, and for the selection in high contrast, where a faint lift is not enough.
    private void ApplySurface(bool selectionChanged = false)
    {
        var hover = IsMouseOver;
        var highContrast = (bool)GetValue(HighContrastProperty);
        var surface = (IsSelected, hover, IsKeyboardFocused, highContrast);
        // A rebind of the same state must not cut a selection short.
        if (_fading && surface == _surface) return;
        _surface = surface;
        _fading = false;
        _fade++;
        var (background, border) = (Background, BorderBrush);
        if (IsSelected || hover)
            SetResourceReference(BackgroundProperty, IsSelected
                ? hover ? "WidgetModuleSelectedHoverBrush" : "WidgetModuleSelectedBrush"
                : "WidgetModuleHoverBrush");
        // Transparent, not null, so the whole module still takes clicks and drags.
        else Background = System.Windows.Media.Brushes.Transparent;
        if (IsKeyboardFocused) SetResourceReference(BorderBrushProperty,
            highContrast ? SystemColors.HighlightBrushKey : "AccentBrush");
        else if (IsSelected && highContrast) SetResourceReference(BorderBrushProperty, SystemColors.ControlTextBrushKey);
        else BorderBrush = System.Windows.Media.Brushes.Transparent;
        if (!selectionChanged || highContrast || !IsVisible || !WidgetMotion.Animates) return;

        // The theme brushes above are the destination. Until the change has settled, a private
        // copy moves between the two colours; the shared brushes are never animated.
        var fade = _fade;
        _fading = true;
        Fade(BackgroundProperty, background, () =>
        {
            if (fade != _fade) return;
            _fading = false;
            ApplySurface();
        });
        Fade(BorderBrushProperty, border, null);
    }

    private void Fade(DependencyProperty property, System.Windows.Media.Brush? from, Action? settled)
    {
        var start = (from as SolidColorBrush)?.Color ?? Colors.Transparent;
        var end = (GetValue(property) as SolidColorBrush)?.Color ?? Colors.Transparent;
        // "Transparent" is clear white; fading through it would flash pale on a dark widget.
        if (start.A == 0) start = System.Windows.Media.Color.FromArgb(0, end.R, end.G, end.B);
        if (end.A == 0) end = System.Windows.Media.Color.FromArgb(0, start.R, start.G, start.B);
        var brush = new SolidColorBrush(end);
        var change = new ColorAnimation(start, end, SelectTime) { FillBehavior = FillBehavior.Stop };
        if (settled is not null) change.Completed += (_, _) => settled();
        SetValue(property, brush);
        brush.BeginAnimation(SolidColorBrush.ColorProperty, change);
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        ApplySurface();
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        _spacePressedProfile = null;
        base.OnLostKeyboardFocus(e);
        ApplySurface();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Keyboard.Modifiers != ModifierKeys.None) return;
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            if (!e.IsRepeat) RequestDetails();
        }
        else if (e.Key == Key.Space)
        {
            e.Handled = true;
            if (!e.IsRepeat) _spacePressedProfile = ProfileId;
        }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.Key != Key.Space || _spacePressedProfile is null) return;
        var pressed = _spacePressedProfile;
        _spacePressedProfile = null;
        e.Handled = true;
        if (IsKeyboardFocused && Keyboard.Modifiers == ModifierKeys.None && ProfileId == pressed)
            RequestDetails();
    }

    private void RequestDetails()
    {
        if (IsEnabled && IsVisible && !string.IsNullOrEmpty(ProfileId)) DetailsRequested?.Invoke();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new AccountModuleAutomationPeer(this);

    private sealed class AccountModuleAutomationPeer(WidgetAccountModuleView owner)
        : FrameworkElementAutomationPeer(owner), IInvokeProvider
    {
        protected override string GetClassNameCore() => nameof(WidgetAccountModuleView);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Button;
        public override object? GetPattern(PatternInterface patternInterface) =>
            patternInterface == PatternInterface.Invoke ? this : base.GetPattern(patternInterface);
        public void Invoke()
        {
            if (!owner.IsEnabled) throw new ElementNotEnabledException();
            var requestedProfile = owner.ProfileId;
            owner.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (owner.ProfileId == requestedProfile) owner.RequestDetails();
            }));
        }
    }

    public void Bind(CodexAccountView account, WidgetAccountModel model)
    {
        if (ProfileId != model.ProfileId) _spacePressedProfile = null;
        // Another account taking this slot, a first bind and a hidden widget all land directly.
        var previous = Model?.ProfileId == model.ProfileId ? Model : null;
        var animate = previous is not null && IsVisible && WidgetMotion.Animates;
        Model = model;
        ProfileId = model.ProfileId;
        _badge.Provider = model.Provider;
        NameText.Text = model.DisplayName;
        // The module width is fixed, so a long nickname is trimmed here and stays whole in the tooltip.
        NameText.ToolTip = model.DisplayName;

        ApplyRing(model, animate && previous!.Ring.IsAvailable);
        ApplyPeriods(model);
        var urgency = WidgetMiniModel.From(model);
        _ping.SetResourceReference(Shape.StrokeProperty, urgency.DotBrushKey);
        if (previous is null) StopPing();
        if (animate && urgency.IsMoreUrgentThan(_urgency)) Ping();
        _urgency = urgency;

        StatusText.Text = model.StatusText;
        StatusText.Visibility = model.ShowStatusRow ? Visibility.Visible : Visibility.Collapsed;
        StatusArea.Visibility = model.ShowStatusRow ? Visibility.Visible : Visibility.Collapsed;
        var status = model.StatusPresentation;
        var warning = status?.IsWarning ?? model.IsStale;
        StatusAgeText.Text = status?.AgeText ?? "";
        StatusAgeText.Visibility = model.ShowStatusRow && !string.IsNullOrEmpty(StatusAgeText.Text)
            ? Visibility.Visible : Visibility.Collapsed;
        var active = model.ShowStatusRow && (model.IsRefreshing || (!warning && account.IsSigningIn));
        StatusWarningIcon.Visibility = model.ShowStatusRow && warning && !active ? Visibility.Visible : Visibility.Collapsed;
        StatusActivityIcon.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        StatusActivityIcon.SetResourceReference(Shape.StrokeProperty, warning ? "StaleBrush" : "AccentBrush");
        StatusInfoIcon.Visibility = model.ShowStatusRow && !warning && !active ? Visibility.Visible : Visibility.Collapsed;
        var details = status?.DetailText ?? model.Tooltip;
        StatusDetailText.Text = string.Join(Environment.NewLine, details.Split(Environment.NewLine)
            .Where(line => line != model.StatusText));
        StatusText.ToolTip = details;
        StatusAgeText.ToolTip = details;
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, status?.BrushKey ?? (warning ? "StaleBrush" : "MutedBrush"));
        StatusText.FontWeight = warning ? FontWeights.SemiBold : FontWeights.Normal;
        System.Windows.Automation.AutomationProperties.SetName(StatusArea, model.IsRefreshing && warning
            ? UiText.T("Checking…", "확인 중…") + " · " + model.StatusText : model.StatusText);
        System.Windows.Automation.AutomationProperties.SetHelpText(StatusArea, details);
        UpdateStatusAnimation();
        if (!model.ShowStatusRow) StatusTooltip.IsOpen = false;

        IsSelected = model.IsSelected;
        ApplySurface(selectionChanged: animate && previous!.IsSelected != model.IsSelected);

        ToolTip = model.Tooltip;
        System.Windows.Automation.AutomationProperties.SetName(this, AutomationText(model));
        System.Windows.Automation.AutomationProperties.SetHelpText(this, (status?.DetailText ?? model.Tooltip)
            + Environment.NewLine + (model.IsSelected
                ? UiText.T("Press Enter or Space to open or close account details.", "Enter 또는 Space를 눌러 계정 상세를 열거나 닫습니다.")
                : UiText.T("Press Enter or Space to show this account and open its details.", "Enter 또는 Space를 눌러 이 계정을 표시하고 상세를 엽니다.")));

        // BindAccounts measures immediately, before WPF propagates quota-row changes. A direct
        // Measure stops at the first valid ancestor, so a period line added deep inside would
        // keep the old height (Cursor's Grok Bot row then sat below the window). Invalidate the
        // whole module so that measure reaches every changed row.
        InvalidateMeasureDeep(this);
    }

    private static void InvalidateMeasureDeep(DependencyObject element)
    {
        if (element is UIElement ui) ui.InvalidateMeasure();
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
            InvalidateMeasureDeep(VisualTreeHelper.GetChild(element, i));
    }

    // Three rings and then still, on the account that became more urgent. The colour and the
    // numbers stay; this only says that they just changed.
    private void Ping()
    {
        var length = TimeSpan.FromSeconds(1.1);
        var repeat = new RepeatBehavior(3);
        var fade = new DoubleAnimation(0.8, 0, length) { RepeatBehavior = repeat, FillBehavior = FillBehavior.Stop };
        fade.Completed += (_, _) => IsPinging = false;
        IsPinging = true;
        var grow = new DoubleAnimation(1, 1.25, length) { RepeatBehavior = repeat, FillBehavior = FillBehavior.Stop };
        _pingScale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        _pingScale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        _ping.BeginAnimation(OpacityProperty, fade);
    }

    // The signal belongs to the account that had it, not to the next one in this slot.
    private void StopPing()
    {
        IsPinging = false;
        _pingScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        _pingScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        _ping.BeginAnimation(OpacityProperty, null);
    }

    private void UpdateStatusAnimation()
    {
        if (IsLoaded && IsVisible && WidgetMotion.Animates && StatusActivityIcon.Visibility == Visibility.Visible)
        {
            if (_statusClock is null)
            {
                _statusClock = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1)) { RepeatBehavior = RepeatBehavior.Forever }.CreateClock();
                _statusRotation.ApplyAnimationClock(RotateTransform.AngleProperty, _statusClock);
            }
        }
        else
        {
            FlyoutWindow.StopClock(ref _statusClock);
            _statusRotation.ApplyAnimationClock(RotateTransform.AngleProperty, null);
            _statusRotation.Angle = 0;
        }
    }

    private static string AutomationText(WidgetAccountModel model)
    {
        var periods = model.Periods.Select(period =>
            $"{period.PeriodLabel} {period.CadenceLabel} {period.ShownText}"
            + (string.IsNullOrEmpty(period.ResetText) ? "" : $" · {UiText.WidgetReset} {period.ResetText}")
            + (period.PaceWarning is null ? "" : $" · {period.PaceWarning}"));
        return string.Join(" · ", new[]
        {
            model.DisplayName,
            model.Provider.Name(),
            UsageRingBands.WithLabel(model.Ring.ShownSubLabel.Replace(Environment.NewLine, " ")
                + " " + model.Ring.ShownValueText, model.Ring)
        }.Concat(periods)
            .Append(model.IsRefreshing && model.StatusText != UiText.T("Checking…", "확인 중…")
                ? UiText.T("Checking…", "확인 중…") : null)
            .Append(model.StatusText).Append(model.StatusPresentation?.AgeText)
            .Where(part => !string.IsNullOrEmpty(part)))
            + (model.IsSelected ? UiText.T(" · Selected", " · 선택됨") : "");
    }

    private void ApplyRing(WidgetAccountModel model, bool animate = false)
    {
        var ring = model.Ring;
        // The number, its caption and the fill share one basis (UsageDisplay). An exhausted
        // limit names itself instead of relying on an empty or full ring.
        RingValueText.Text = model.RingShownValueText;
        // About 100% is the only number too long for the hole at the usual size.
        RingValueText.FontSize = UsageDisplay.ShowsUsed && ring.IsApproximateZero ? 11 : RingValueSize;
        RingUsedLabel.Text = ring.IsExhausted ? UsageRingBands.Label(UsageRingBand.Exhausted) : UsageDisplay.Caption;
        RingUsedLabel.SetResourceReference(TextBlock.ForegroundProperty, ring.IsExhausted ? "RingExhaustedBrush" : "MutedBrush");
        RingUsedLabel.FontWeight = ring.IsExhausted ? FontWeights.SemiBold : FontWeights.Normal;
        // The short "Left" or "Used" caption can be read at 10; the longer limit-reached label keeps the
        // smaller size that fits inside the ring.
        RingUsedLabel.FontSize = ring.IsExhausted ? 8.5 : 10;
        // Only the ring's repeated caption is shortened. The adjacent allowance rows,
        // cadence headings, tooltip and accessible name keep the complete quota name.
        RingTargetText.Text = model.RingTargetLabel switch
        {
            "Cursor Models" => "Cursor",
            "Other Models" => "Other",
            var target => target ?? ""
        };
        // Without its period lines a compact module names the ring's period above the value.
        if (IsCompact && RingTargetText.Text.Length == 0 && ring.Window is { } compactWindow)
            RingTargetText.Text = CodexDisplayFormatting.DurationLabel(compactWindow.WindowDurationMinutes);
        RingTargetText.Visibility = RingTargetText.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        RingTargetText.ToolTip = ring.ShownSubLabel;
        // The tooltip keeps both precise values: the one the ring fills, then the other.
        _ringHost.ToolTip = UsageRingBands.WithLabel(
            ring.ShownSubLabel.Replace(Environment.NewLine, " ") + " " + ring.ShownValueText + " · "
                + (UsageDisplay.ShowsUsed ? UiText.WidgetLeft(ring.RemainingValueText)
                    : UiText.CodexLegendUsed + " " + ring.CenterValueText), ring);
        // Quota colors describe the last received values. Freshness has its own header icon.
        RingValueText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        var arcBrushKey = UsageRingBands.ArcBrushKey(ring.ShownBand);
        _ringArc.SetResourceReference(Shape.StrokeProperty, arcBrushKey);
        _ringFull.SetResourceReference(Shape.StrokeProperty, arcBrushKey);
        _ringTrack.SetResourceReference(Shape.StrokeProperty, ring.IsAvailable ? "SwitcherTrackBrush" : "DisabledBrush");

        WidgetMotion.Move(this, RingPercentProperty, ring.IsAvailable ? ring.FillPercent ?? 0 : 0, ValueTime,
            animate && ring.IsAvailable);
        DrawRing();
    }

    private void DrawRing()
    {
        var known = Model?.Ring.FillPercent is not null;
        var arc = RingGeometry.ComputeFillArc(known ? (double)GetValue(RingPercentProperty) : null, RingCenter, RingCenter, RingRadius);
        _ringArc.Visibility = arc.Visible ? Visibility.Visible : Visibility.Collapsed;
        _ringFull.Visibility = arc.IsFullCircle ? Visibility.Visible : Visibility.Collapsed;
        if (!arc.Visible) return;
        // Qualified: the desktop project also imports WinForms, where Point and Size differ.
        _ringFigure.StartPoint = new System.Windows.Point(arc.Start.X, arc.Start.Y);
        _ringSegment.Point = new System.Windows.Point(arc.End.X, arc.End.Y);
        _ringSegment.Size = new System.Windows.Size(RingRadius, RingRadius);
        _ringSegment.IsLargeArc = arc.IsLargeArc;
    }

    private void ApplyPeriods(WidgetAccountModel model)
    {
        // Rebuild only when the period shape changes; a countdown tick just rewrites text.
        if (Periods.Count != model.Periods.Count)
        {
            _periodPanel.Children.Clear();
            var rebuilt = new List<WidgetPeriodLineView>(model.Periods.Count);
            foreach (var _ in model.Periods)
            {
                var line = new WidgetPeriodLineView();
                _periodPanel.Children.Add(line);
                rebuilt.Add(line);
            }
            Periods = rebuilt;
        }
        var isCursor = CursorUsagePresentation.IsCursor(model.Provider);
        for (var i = 0; i < model.Periods.Count; i++)
        {
            var line = model.Periods[i];
            var startsGroup = isCursor && (i == 0 || line.CadenceLabel != model.Periods[i - 1].CadenceLabel
                || line.ResetsAt != model.Periods[i - 1].ResetsAt);
            Periods[i].Margin = new Thickness(0, i == 0 || isCursor && !startsGroup ? 0 : 3, 0, 0);
            Periods[i].Bind(line, isCursor, startsGroup);
        }
    }
}

/// <summary>
/// One period inside a module: its name, when it resets and what is left. Cursor's limits share
/// one heading per cadence, which then carries the reset for all of them.
/// </summary>
public sealed class WidgetPeriodLineView : StackPanel
{
    public TextBlock CadenceText { get; } = new()
    {
        FontSize = 10.5, LineHeight = 14, LineStackingStrategy = LineStackingStrategy.BlockLineHeight
    };
    public TextBlock PeriodText { get; } = new()
    {
        FontSize = 12, LineHeight = 16, LineStackingStrategy = LineStackingStrategy.BlockLineHeight
    };
    public TextBlock ShownText { get; } = new()
    {
        FontSize = 12, LineHeight = 16, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Right
    };
    public TextBlock ResetText { get; } = new()
    {
        FontSize = 10.5, LineHeight = 14, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        TextAlignment = TextAlignment.Right, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center
    };
    // Wide enough for 100%, so the countdowns of neighbouring lines end in the same column.
    private const double ValueWidth = 31;
    private readonly WrapLine _head = new() { Visibility = Visibility.Collapsed };
    private readonly WrapLine _line = new();

    public WidgetPeriodLineView()
    {
        Tag = "WidgetPeriodLine";
        CadenceText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        ResetText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        _head.Children.Add(CadenceText);
        _line.Children.Add(PeriodText);
        _line.Children.Add(ShownText);
        _line.Children.Add(ResetText);
        Grid.SetColumn(ShownText, 2);
        Children.Add(_head);
        Children.Add(_line);
    }

    public void Bind(WidgetPeriodLine line, bool isCursor = false, bool startsGroup = false)
    {
        PeriodText.Text = line.PeriodLabel;
        // The limit in the ring is named in stronger text. An accent colour read as "the model
        // used last", which the summary cannot know.
        PeriodText.FontWeight = line.IsRepresentative ? FontWeights.SemiBold : FontWeights.Normal;
        PeriodText.SetResourceReference(TextBlock.ForegroundProperty, line.IsRepresentative ? "TextBrush" : "MutedBrush");
        // Cursor's names stay whole beside a long monetary value.
        PeriodText.TextWrapping = isCursor ? TextWrapping.Wrap : TextWrapping.NoWrap;
        CadenceText.Text = startsGroup ? line.CadenceLabel : "";
        CadenceText.Visibility = _head.Visibility = startsGroup ? Visibility.Visible : Visibility.Collapsed;
        var resetParent = isCursor ? _head : _line;
        if (!ReferenceEquals(ResetText.Parent, resetParent))
        {
            ((WrapLine)ResetText.Parent).Children.Remove(ResetText);
            resetParent.Children.Add(ResetText);
        }
        ShownText.Text = line.ValueText;
        ShownText.MinWidth = isCursor ? 0 : ValueWidth;
        ShownText.Margin = new Thickness(4, 0, 0, 0);
        ShownText.SetResourceReference(TextBlock.ForegroundProperty, line.Band switch
        {
            UsageRingBand.Exhausted => "DangerBrush",
            UsageRingBand.NearLimit => "NearLimitTextBrush",
            _ => "TextBrush"
        });
        ResetText.Text = line.ShownResetText;
        ResetText.SetResourceReference(TextBlock.ForegroundProperty, line.PaceWarning is null ? "MutedBrush" : "NearLimitTextBrush");
        ResetText.Visibility = string.IsNullOrEmpty(line.ResetText) || (isCursor && !startsGroup)
            ? Visibility.Collapsed : Visibility.Visible;
        // The countdown stays readable; the exact local reset time is one hover away.
        var resetTip = line.ResetTooltip is null ? null : UiText.WidgetReset + " " + line.ResetTooltip;
        ResetText.ToolTip = line.PaceWarning is null ? resetTip
            : resetTip is null ? line.PaceWarning : line.PaceWarning + Environment.NewLine + resetTip;
        ToolTip = line.Tooltip;
        PeriodText.ToolTip = !line.IsRepresentative ? null
            : (isCursor ? UiText.T("Shown in the ring as the representative limit. It does not mean the model used last.",
                "링에 표시하는 대표 한도입니다. 최근 사용한 모델을 뜻하지 않습니다.")
            : UiText.T("Shown in the ring", "링에 표시되는 기간"))
                + (line.Tooltip is null ? "" : Environment.NewLine + line.Tooltip);
    }

    /// <summary>
    /// A name, a countdown and a value on one row. A long localized unknown or elapsed state
    /// moves to its own row, keeping its full text and size.
    /// </summary>
    private sealed class WrapLine : Grid
    {
        private const double Gap = 6;

        public WrapLine()
        {
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        protected override System.Windows.Size MeasureOverride(System.Windows.Size constraint)
        {
            if (Children[^1] is TextBlock { Visibility: Visibility.Visible, TextAlignment: TextAlignment.Right } reset && GetColumn(reset) != 2)
            {
                // Judged with the gap of one row whatever the last pass left, so the answer never flips.
                var width = Gap - reset.Margin.Left;
                foreach (UIElement child in Children)
                {
                    child.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
                    width += child.DesiredSize.Width;
                }
                var stacked = width > constraint.Width;
                SetRow(reset, stacked ? 1 : 0);
                SetColumn(reset, stacked ? 0 : 1);
                SetColumnSpan(reset, stacked ? 3 : 1);
                reset.Margin = new Thickness(stacked ? 0 : Gap, 0, 0, 0);
            }
            return base.MeasureOverride(constraint);
        }
    }
}
