using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace DmOM.App.Controls;

/// <summary>A ScrollViewer that fades its top/bottom edge when content is clipped.</summary>
public sealed class FadeScrollViewer : ScrollViewer
{
    private FrameworkElement? _topFade;
    private FrameworkElement? _bottomFade;

    static FadeScrollViewer()
    {
        DefaultStyleKeyProperty.OverrideMetadata(
            typeof(FadeScrollViewer),
            new FrameworkPropertyMetadata(typeof(FadeScrollViewer)));
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _topFade = GetTemplateChild("PART_TopFade") as FrameworkElement;
        _bottomFade = GetTemplateChild("PART_BottomFade") as FrameworkElement;
        ScrollChanged += (_, _) => UpdateFades();
        UpdateFades();
    }

    private void UpdateFades()
    {
        bool showTop = VerticalOffset > 0.5;
        bool showBottom = VerticalOffset + ViewportHeight < ScrollableHeight - 0.5;
        Fade(_topFade, showTop);
        Fade(_bottomFade, showBottom);
    }

    private static void Fade(FrameworkElement? element, bool show)
    {
        if (element is null) return;
        var animation = new DoubleAnimation(show ? 1 : 0, TimeSpan.FromMilliseconds(160))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        element.BeginAnimation(OpacityProperty, animation);
    }
}
