using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace AstraCosmeris_
{
    internal static class AstraWindowTransitions
    {
        private static readonly DependencyProperty IsSoftClosingProperty =
            DependencyProperty.RegisterAttached(
                "IsSoftClosing",
                typeof(bool),
                typeof(AstraWindowTransitions),
                new PropertyMetadata(false));

        public static void EnableSoftClose(Window window)
        {
            window.Closing += (_, e) =>
            {
                if ((bool)window.GetValue(IsSoftClosingProperty) || !window.IsVisible || window.Opacity <= 0.05)
                    return;

                e.Cancel = true;
                window.SetValue(IsSoftClosingProperty, true);
                AnimateOut(window, () => window.Close());
            };
        }

        private static void AnimateOut(Window window, Action completed)
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(170))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };
            fade.Completed += (_, _) => completed();

            window.BeginAnimation(UIElement.OpacityProperty, fade);

            if (window.Content is not FrameworkElement content) return;

            content.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
            if (content.RenderTransform is not ScaleTransform scale)
            {
                scale = new ScaleTransform(1, 1);
                content.RenderTransform = scale;
            }

            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.96, TimeSpan.FromMilliseconds(170)) { EasingFunction = ease });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.96, TimeSpan.FromMilliseconds(170)) { EasingFunction = ease });
        }
    }
}
