using System.Windows.Controls;
using CycleArc.Providers.Usage;

namespace CycleArc.UI;

public sealed class UsageProviderBadge : Border
{
    private readonly TextBlock _label;
    private UsageProviderId _provider = UsageProviderId.Codex;
    public UsageProviderId Provider
    {
        get => _provider;
        set
        {
            _provider = value;
            _label.Text = value.Name();
            System.Windows.Automation.AutomationProperties.SetName(this, _label.Text);
        }
    }

    /// <summary>Plain muted words instead of a chip, where the name only labels what is beside it.</summary>
    public bool Quiet
    {
        set
        {
            if (!value) return;
            Padding = BorderThickness = new Thickness(0);
            Background = System.Windows.Media.Brushes.Transparent;
            _label.FontSize = 12;
            _label.FontWeight = FontWeights.Normal;
            _label.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        }
    }

    public UsageProviderBadge()
    {
        Tag = "UsageProviderBadge";
        CornerRadius = new CornerRadius(10);
        Padding = new Thickness(8, 2, 8, 2);
        BorderThickness = new Thickness(1);
        VerticalAlignment = VerticalAlignment.Center;
        SetResourceReference(BackgroundProperty, "ProviderBadgeBackgroundBrush");
        SetResourceReference(BorderBrushProperty, "ProviderBadgeBorderBrush");
        _label = new TextBlock
        {
            Text = UiText.CodexProviderName, FontSize = 11, FontWeight = FontWeights.SemiBold
        };
        _label.SetResourceReference(TextBlock.ForegroundProperty, "ProviderBadgeTextBrush");
        Child = _label;
    }
}
