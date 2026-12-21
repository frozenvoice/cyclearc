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
    // Two 30-DIP period lines and their 4-DIP gap share the ring's vertical extent.
    internal const double RingDiameter = 64;
    private const double RingStroke = 6;
    private const double RingRadius = (RingDiameter - RingStroke) / 2;
    private const double RingCenter = RingDiameter / 2;

    private readonly Border _avatarHost = new() { Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly UsageProviderBadge _badge = new();
    private readonly Ellipse _ringTrack = new() { Width = RingDiameter, Height = RingDiameter, StrokeThickness = RingStroke };
    private readonly Ellipse _ringFull = new() { Width = RingDiameter, Height = RingDiameter, StrokeThickness = RingStroke, Visibility = Visibility.Collapsed };
    private readonly Path _ringArc = new() { StrokeThickness = RingStroke, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Visibility = Visibility.Collapsed };
    private readonly PathFigure _ringFigure = new() { IsClosed = false };
    private readonly ArcSegment _ringSegment = new() { SweepDirection = SweepDirection.Clockwise };
    private readonly StackPanel _periodPanel = new() { VerticalAlignment = VerticalAlignment.Center };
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
    private readonly ScaleTransform _pillScale = new();
    private WidgetMiniModel? _urgency;
    private (bool Selected, bool Hover, bool Focused, bool HighContrast) _surface;
    private int _fade;
    private bool _fading;
    internal bool IsPinging { get; private set; }
    private AnimationClock? _statusClock;

    // Selection is a short accent pill on a slightly lifted surface. The surface and its neutral
    // border mark the area; the accent stays this small so it never reads as a divider or as
    // one of the blue usage bars. It sits in the left padding, 1 DIP inside the border.
    internal const double SelectionPillWidth = 3;
    internal const double SelectionPillHeight = 22;
    private const double SurfaceBorder = 1;
    private static readonly Thickness SurfacePadding = new(10, 7, 9, 7);
    private readonly Border _selectionPill = new()
    {
        Width = SelectionPillWidth, Height = SelectionPillHeight, CornerRadius = new CornerRadius(1.5),
        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(-SurfacePadding.Left + SurfaceBorder, 0, 0, 0),
        IsHitTestVisible = false, Visibility = Visibility.Collapsed
    };

    public TextBlock NameText { get; } = new()
    {
        FontSize = 12, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis,
        TextWrapping = TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Center
    };

    public TextBlock RingValueText { get; } = new()
    {
        FontSize = 15, FontWeight = FontWeights.Bold,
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
        // Border plus padding keeps the earlier 11/10 horizontal and 8 vertical insets, so
        // selecting an account never moves its content or changes the module size.
        Padding = SurfacePadding;
        CornerRadius = new CornerRadius(8);
        BorderThickness = new Thickness(SurfaceBorder);
        Focusable = true;
        // A press shows the account's details; the window turns this into the move cursor once
        // the press has become a drag.
        Cursor = System.Windows.Input.Cursors.Hand;
        _selectionPill.RenderTransform = _pillScale;
        _selectionPill.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
        KeyboardNavigation.SetIsTabStop(this, true);
        SetResourceReference(HighContrastProperty, SystemParameters.HighContrastKey);
        _selectionPill.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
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
        _ringTrack.SetResourceReference(Shape.StrokeProperty, "LineBrush");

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

        var identity = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(_avatarHost, Dock.Left);
        DockPanel.SetDock(_badge, Dock.Right);
        DockPanel.SetDock(StatusArea, Dock.Right);
        _badge.Margin = new Thickness(6, 0, 0, 0);
        identity.Children.Add(_avatarHost);
        identity.Children.Add(_badge);
        identity.Children.Add(StatusArea);
        identity.Children.Add(NameText);

        var body = new Grid { Margin = new Thickness(0, 7, 0, 0) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _ping.RenderTransform = _pingScale;
        body.Children.Add(_ping);
        body.Children.Add(_ringHost);
        _periodPanel.Margin = new Thickness(9, 0, 0, 0);
        Grid.SetColumn(_periodPanel, 1);
        body.Children.Add(_periodPanel);

        var content = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
        content.Children.Add(identity);
        content.Children.Add(body);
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
        var surface = new Grid();
        surface.Children.Add(content);
        surface.Children.Add(_selectionPill);
        Child = surface;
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
        Grid.SetColumnSpan(_ringHost, compact ? 2 : 1);
        Grid.SetColumnSpan(_ping, compact ? 2 : 1);
        _ping.HorizontalAlignment = _ringHost.HorizontalAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Left;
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
    internal FrameworkElement SelectionPill => _selectionPill;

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

    // Rest is the widget ground; hover and selected each lift it one small step. The neutral
    // border belongs to the selected surface only, and the pill never changes size on hover.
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
        else if (IsSelected) SetResourceReference(BorderBrushProperty, "LineBrush");
        else BorderBrush = System.Windows.Media.Brushes.Transparent;
        _selectionPill.Visibility = IsSelected ? Visibility.Visible : Visibility.Collapsed;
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
        if (!IsSelected) return;
        _selectionPill.BeginAnimation(OpacityProperty, Settle(0));
        _pillScale.BeginAnimation(ScaleTransform.ScaleYProperty, Settle(0.3));
    }

    private static DoubleAnimation Settle(double from) => new(from, 1, SelectTime)
    {
        EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop
    };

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
        var avatar = AccountSummary.AvatarFor(account, 22, _avatarHost.Child);
        if (!ReferenceEquals(_avatarHost.Child, avatar)) _avatarHost.Child = avatar;
        _badge.Provider = model.Provider;
        NameText.Text = model.DisplayName;
        // The module width is fixed, so a long nickname is trimmed here and stays whole in the tooltip.
        NameText.ToolTip = model.DisplayName;

        ApplyRing(model, animate && previous!.Ring.IsAvailable);
        ApplyPeriods(model, animate);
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
            + Environment.NewLine + UiText.T("Press Enter or Space to open account details.",
                "Enter 또는 Space를 눌러 계정 상세를 확인하세요."));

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
            $"{period.PeriodLabel} {period.CadenceLabel} {period.RemainingText}"
            + (string.IsNullOrEmpty(period.ResetText) ? "" : $" · {UiText.WidgetReset} {period.ResetText}"));
        return string.Join(" · ", new[]
        {
            model.DisplayName,
            model.Provider.Name(),
            UsageRingBands.WithLabel(model.Ring.RemainingSubLabel.Replace(Environment.NewLine, " ")
                + " " + model.Ring.RemainingValueText, model.Ring)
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
        // The ring fills with what is left of the represented limit, so its value is the
        // widget-precision remainder. An exhausted limit names itself instead of an empty ring.
        RingValueText.Text = model.RingRemainingValueText;
        RingUsedLabel.Text = ring.IsExhausted ? UsageRingBands.Label(UsageRingBand.Exhausted) : UiText.CodexLegendRemaining;
        RingUsedLabel.SetResourceReference(TextBlock.ForegroundProperty, ring.IsExhausted ? "RingExhaustedBrush" : "MutedBrush");
        RingUsedLabel.FontWeight = ring.IsExhausted ? FontWeights.SemiBold : FontWeights.Normal;
        // The short "Left" caption can be read at 10; the longer limit-reached label keeps the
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
        RingTargetText.ToolTip = ring.CenterSubLabel;
        // The tooltip keeps both precise values: what is left (the fill) and what was used.
        _ringHost.ToolTip = UsageRingBands.WithLabel(
            ring.RemainingSubLabel.Replace(Environment.NewLine, " ") + " " + ring.RemainingValueText
                + " · " + UiText.CodexLegendUsed + " " + ring.CenterValueText, ring);
        // Quota colors describe the last received values. Freshness has its own header icon.
        RingValueText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        var arcBrushKey = UsageRingBands.ArcBrushKey(ring.Band);
        _ringArc.SetResourceReference(Shape.StrokeProperty, arcBrushKey);
        _ringFull.SetResourceReference(Shape.StrokeProperty, arcBrushKey);
        _ringTrack.SetResourceReference(Shape.StrokeProperty, ring.IsAvailable ? "LineBrush" : "DisabledBrush");

        WidgetMotion.Move(this, RingPercentProperty, ring.IsAvailable ? ring.RemainingPercent ?? 0 : 0, ValueTime,
            animate && ring.IsAvailable);
        DrawRing();
    }

    private void DrawRing()
    {
        var known = Model?.Ring.RemainingPercent is not null;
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

    private void ApplyPeriods(WidgetAccountModel model, bool animate)
    {
        // Rebuild only when the period shape changes; a countdown tick just rewrites text.
        if (Periods.Count != model.Periods.Count)
        {
            _periodPanel.Children.Clear();
            var rebuilt = new List<WidgetPeriodLineView>(model.Periods.Count);
            foreach (var _ in model.Periods)
            {
                var line = new WidgetPeriodLineView { Margin = new Thickness(0, rebuilt.Count == 0 ? 0 : 4, 0, 0) };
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
            Periods[i].Margin = new Thickness(0, i == 0 ? 0 : isCursor ? startsGroup ? 4 : 0 : 4, 0, 0);
            Periods[i].Bind(line, isCursor, startsGroup, animate);
        }
    }
}

/// <summary>One period inside a module: its name, what is left, and when it resets.</summary>
public sealed class WidgetPeriodLineView : StackPanel
{
    private static readonly DependencyProperty BarPercentProperty = DependencyProperty.Register(
        "BarPercent", typeof(double), typeof(WidgetPeriodLineView),
        new PropertyMetadata(0d, (owner, _) => ((WidgetPeriodLineView)owner).DrawBar()));
    private string? _barOf;
    public TextBlock CadenceText { get; } = new()
    {
        FontSize = 10.5, LineHeight = 14, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        Margin = new Thickness(8, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left,
        Visibility = Visibility.Collapsed
    };
    public TextBlock PeriodText { get; } = new()
    {
        FontSize = 12, LineHeight = 16, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        TextTrimming = TextTrimming.CharacterEllipsis
    };
    public TextBlock RemainingText { get; } = new()
    {
        FontSize = 12, LineHeight = 16, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Right,
        HorizontalAlignment = HorizontalAlignment.Right
    };
    public TextBlock ResetText { get; } = new()
    {
        FontSize = 10.5, LineHeight = 14, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        TextAlignment = TextAlignment.Right, HorizontalAlignment = HorizontalAlignment.Right
    };
    private readonly Ellipse _representative = new()
    {
        Width = 4, Height = 4, Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center,
        Visibility = Visibility.Hidden
    };
    private readonly Grid _head = new();
    private readonly CadenceHeaderGrid _cadenceHead = new() { Visibility = Visibility.Collapsed };
    private readonly DockPanel _label = new() { LastChildFill = true };
    // A limit that is not in the ring gets a small remaining bar in the otherwise empty
    // space left of its reset countdown, so the line keeps its height.
    private readonly Grid _foot = new();
    // One length everywhere, so a bar beside a countdown and a bar on its own row read as the
    // same mark; the fill inside it is the remainder. Its column gives way to a long countdown
    // instead of clipping the bar, so the fill always stays proportional.
    internal const double PeriodBarWidth = 56;
    private readonly Grid _bar = new() { Height = 4, VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(12, 0, 6, 0), Tag = "WidgetPeriodBar", Visibility = Visibility.Collapsed };
    private readonly Border _barFill = new() { CornerRadius = new CornerRadius(2) };

    public WidgetPeriodLineView()
    {
        Tag = "WidgetPeriodLine";
        PeriodText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        CadenceText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        ResetText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        _representative.SetResourceReference(Shape.FillProperty, "AccentBrush");

        _head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _head.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _head.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        DockPanel.SetDock(_representative, Dock.Left);
        _label.Children.Add(_representative);
        _label.Children.Add(PeriodText);
        _head.Children.Add(_label);
        Grid.SetColumn(RemainingText, 1);
        _head.Children.Add(RemainingText);
        var track = new Border { CornerRadius = new CornerRadius(2) };
        track.SetResourceReference(Border.BackgroundProperty, "LineBrush");
        Grid.SetColumnSpan(track, 2);
        _bar.ColumnDefinitions.Add(new ColumnDefinition());
        _bar.ColumnDefinitions.Add(new ColumnDefinition());
        _bar.Children.Add(track);
        _bar.Children.Add(_barFill);
        // [bar, at most its fixed length] [spare space] [countdown, right-aligned as before]
        // The heavy weight lets the bar column fill up to its cap before the spare column gets any.
        _foot.ColumnDefinitions.Add(new ColumnDefinition
        {
            Width = new GridLength(1000, GridUnitType.Star), MaxWidth = PeriodBarWidth + 18
        });
        _foot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _foot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _foot.Children.Add(_bar);
        Grid.SetColumn(ResetText, 2);
        _foot.Children.Add(ResetText);
        _cadenceHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _cadenceHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _cadenceHead.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _cadenceHead.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _cadenceHead.Children.Add(CadenceText);
        Children.Add(_cadenceHead);
        Children.Add(_head);
        Children.Add(_foot);
    }

    public void Bind(WidgetPeriodLine line, bool isCursor = false, bool startsGroup = false, bool animate = false)
    {
        PeriodText.Text = line.PeriodLabel;
        // The ring's allowance is named in ordinary text with the ring's own colour on its marker.
        // An accent-coloured name read as "the model used last", which the summary cannot know.
        // Other providers retain their existing period typography.
        PeriodText.FontWeight = isCursor && line.IsRepresentative ? FontWeights.SemiBold : FontWeights.Normal;
        PeriodText.SetResourceReference(TextBlock.ForegroundProperty,
            isCursor && line.IsRepresentative ? "TextBrush" : "MutedBrush");
        PeriodText.TextWrapping = isCursor ? TextWrapping.Wrap : TextWrapping.NoWrap;
        PeriodText.TextTrimming = isCursor ? TextTrimming.None : TextTrimming.CharacterEllipsis;
        // Cursor's cadence is shared once above each group. Keep the actual allowance
        // names and values on one row, allowing a long monetary value to wrap the name.
        _head.ColumnDefinitions[0].Width = isCursor ? new GridLength(1, GridUnitType.Star) : GridLength.Auto;
        _head.ColumnDefinitions[1].Width = isCursor ? GridLength.Auto : new GridLength(1, GridUnitType.Star);
        _label.Margin = new Thickness(0, 0, isCursor ? 4 : 0, 0);
        CadenceText.Text = startsGroup ? line.CadenceLabel : "";
        CadenceText.Visibility = startsGroup ? Visibility.Visible : Visibility.Collapsed;
        _cadenceHead.Visibility = startsGroup ? Visibility.Visible : Visibility.Collapsed;
        // Reuse the countdown's shared style, moving it to the existing cadence heading
        // for Cursor. Rebinding a tick does not rebuild controls or add a footer row.
        Grid resetParent = isCursor ? _cadenceHead : _foot;
        if (!ReferenceEquals(ResetText.Parent, resetParent))
        {
            ((Grid)ResetText.Parent).Children.Remove(ResetText);
            resetParent.Children.Add(ResetText);
            Grid.SetColumn(ResetText, isCursor ? 1 : 2);
            Grid.SetRow(ResetText, 0);
            Grid.SetColumnSpan(ResetText, 1);
        }
        ResetText.Margin = isCursor ? new Thickness(4, 0, 0, 0) : new Thickness(0);
        ToolTip = line.Tooltip;
        RemainingText.Text = line.DisplayRemainingText;
        RemainingText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        ResetText.Text = line.ResetText;
        ResetText.Visibility = string.IsNullOrEmpty(line.ResetText) || (isCursor && !startsGroup)
            ? Visibility.Collapsed : Visibility.Visible;
        // Every limit that is not in the ring gets the same bar when its remainder is known.
        // A missing reset time only removes the countdown text; the bar row then stands alone.
        var showBar = !line.IsRepresentative && line.RemainingPercent is not null;
        _bar.Visibility = showBar ? Visibility.Visible : Visibility.Collapsed;
        // Beside a countdown the bar shares its row; alone it takes a thin row under the value.
        _bar.Margin = !isCursor && ResetText.Visibility == Visibility.Visible
            ? new Thickness(12, 0, 6, 0) : new Thickness(12, 2, 6, 0);
        if (showBar)
        {
            // Only the same limit moves; a line reused for another limit starts at its value.
            WidgetMotion.Move(this, BarPercentProperty, line.RemainingPercent!.Value, WidgetAccountModuleView.ValueTime,
                animate && _barOf == line.PeriodLabel);
            DrawBar();
            _barFill.SetResourceReference(Border.BackgroundProperty, line.BarBrushKey);
        }
        _barOf = showBar ? line.PeriodLabel : null;
        // The countdown stays readable; the exact local reset time is one hover away.
        ResetText.ToolTip = line.ResetTooltip is null ? null : UiText.WidgetReset + " " + line.ResetTooltip;
        // Reserve the marker gutter so both period names start in the same column.
        _representative.Visibility = line.IsRepresentative ? Visibility.Visible : Visibility.Hidden;
        if (line.IsRepresentative)
            _representative.SetResourceReference(Shape.FillProperty, isCursor ? line.BarBrushKey : "AccentBrush");
        _representative.ToolTip = !line.IsRepresentative ? null
            : isCursor ? UiText.T("Shown in the ring as the representative limit. It does not mean the model used last.",
                "링에 표시하는 대표 한도입니다. 최근 사용한 모델을 뜻하지 않습니다.")
            : UiText.T("Shown in the ring", "링에 표시되는 기간");
    }

    private void DrawBar()
    {
        var left = Math.Clamp((double)GetValue(BarPercentProperty), 0, 100);
        _bar.ColumnDefinitions[0].Width = new GridLength(left, GridUnitType.Star);
        _bar.ColumnDefinitions[1].Width = new GridLength(100 - left, GridUnitType.Star);
    }

    private sealed class CadenceHeaderGrid : Grid
    {
        protected override System.Windows.Size MeasureOverride(System.Windows.Size constraint)
        {
            if (Children.Count == 2)
            {
                // Most countdowns fit beside the cadence. Long localized unknown/elapsed
                // states may use a second heading line, preserving full text and font size.
                foreach (UIElement child in Children)
                    child.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
                var stacked = Children[0].DesiredSize.Width + Children[1].DesiredSize.Width > constraint.Width;
                SetColumnSpan(Children[0], stacked ? 2 : 1);
                SetRow(Children[1], stacked ? 1 : 0);
                SetColumn(Children[1], stacked ? 0 : 1);
                SetColumnSpan(Children[1], stacked ? 2 : 1);
            }
            return base.MeasureOverride(constraint);
        }
    }
}
