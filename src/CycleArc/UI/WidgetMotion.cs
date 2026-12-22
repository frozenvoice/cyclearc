using System.Windows.Data;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace CycleArc.UI;

/// <summary>Short, one-off movements shared by the full and mini widgets.</summary>
internal static class WidgetMotion
{
    /// Client-area animation is Windows' own "Animation effects" switch.
    public static bool Animates => SystemParameters.ClientAreaAnimation;

    /// <summary>
    /// The base value is always the destination: when the animation ends, or a rebind arrives in
    /// the middle of it, the property is already where it belongs.
    /// </summary>
    public static void Move(FrameworkElement target, DependencyProperty property, double to, TimeSpan duration, bool animate)
    {
        var from = (double)target.GetValue(property);
        target.SetValue(property, to);
        // A movement still under way would keep covering the new value until its own end.
        target.BeginAnimation(property, null);
        if (!animate || from == to) return;
        target.BeginAnimation(property, new DoubleAnimation(from, to, duration)
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop
        });
    }
}
