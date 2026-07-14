using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using WpfApplication = System.Windows.Application;
using WpfButton = System.Windows.Controls.Button;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfColor = System.Windows.Media.Color;
using WpfCursors = System.Windows.Input.Cursors;
using WpfPoint = System.Windows.Point;

namespace AstraCosmeris_
{
    public sealed class AstraDialogWindow : Window
    {
        private readonly Border card;
        private bool result;

        private AstraDialogWindow(string title, string message, string primaryText, string secondaryText, bool showSecondary)
        {
            title = LanguageManager.TranslateLiteral(title);
            message = LanguageManager.TranslateLiteral(message);
            primaryText = LanguageManager.TranslateLiteral(primaryText);
            secondaryText = LanguageManager.TranslateLiteral(secondaryText);
            AstraWindowTransitions.EnableSoftClose(this);
            Title = title;
            Width = 430;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = WpfBrushes.Transparent;
            ShowInTaskbar = false;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;

            card = new Border
            {
                Background = new SolidColorBrush(WpfColor.FromRgb(253, 248, 226)),
                BorderBrush = new SolidColorBrush(WpfColor.FromRgb(47, 50, 115)),
                BorderThickness = new Thickness(3),
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(22),
                Margin = new Thickness(12),
                RenderTransformOrigin = new WpfPoint(0.5, 0.5),
                RenderTransform = new ScaleTransform(0.94, 0.94),
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    BlurRadius = 18,
                    ShadowDepth = 5,
                    Opacity = 0.32,
                    Color = WpfColor.FromRgb(47, 50, 115)
                }
            };

            var layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var titleBlock = new TextBlock
            {
                Text = title,
                FontSize = 20,
                FontWeight = FontWeights.Black,
                Foreground = new SolidColorBrush(WpfColor.FromRgb(47, 50, 115)),
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetRow(titleBlock, 0);
            layout.Children.Add(titleBlock);

            var messageBlock = new TextBlock
            {
                Text = message,
                FontSize = 14,
                LineHeight = 22,
                Foreground = new SolidColorBrush(WpfColor.FromRgb(51, 51, 51)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 12, 0, 18)
            };
            Grid.SetRow(messageBlock, 1);
            layout.Children.Add(messageBlock);

            var buttons = new StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Horizontal,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Right
            };

            if (showSecondary)
            {
                buttons.Children.Add(CreateButton(secondaryText, false, () =>
                {
                    result = false;
                    Close();
                }));
            }

            buttons.Children.Add(CreateButton(primaryText, true, () =>
            {
                result = true;
                Close();
            }));

            Grid.SetRow(buttons, 2);
            layout.Children.Add(buttons);

            card.Child = layout;
            Content = card;

            Loaded += (_, _) => PlayOpenAnimation();
            KeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    result = false;
                    Close();
                }
            };
        }

        public static bool Confirm(string title, string message, string primaryText = "Confirm", string secondaryText = "Cancel")
        {
            var dialog = new AstraDialogWindow(title, message, primaryText, secondaryText, showSecondary: true);
            AttachOwner(dialog);
            dialog.ShowDialog();
            return dialog.result;
        }

        public static void ShowMessage(string title, string message, string primaryText = "Got it")
        {
            var dialog = new AstraDialogWindow(title, message, primaryText, "", showSecondary: false);
            AttachOwner(dialog);
            dialog.ShowDialog();
        }

        private static WpfButton CreateButton(string text, bool primary, Action action)
        {
            var button = new WpfButton
            {
                Content = text,
                MinWidth = 92,
                Height = 34,
                Margin = new Thickness(8, 0, 0, 0),
                Padding = new Thickness(14, 0, 14, 0),
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.Bold,
                Cursor = WpfCursors.Hand,
                Foreground = primary ? WpfBrushes.White : new SolidColorBrush(WpfColor.FromRgb(47, 50, 115)),
                Background = primary
                    ? new SolidColorBrush(WpfColor.FromRgb(47, 50, 115))
                    : new SolidColorBrush(WpfColor.FromRgb(223, 233, 245))
            };

            button.Resources.Add(typeof(Border), new Style(typeof(Border))
            {
                Setters = { new Setter(Border.CornerRadiusProperty, new CornerRadius(17)) }
            });
            button.Click += (_, _) => action();
            return button;
        }

        private static void AttachOwner(Window dialog)
        {
            Window? owner = WpfApplication.Current.Windows
                .OfType<Window>()
                .Where(w => w.IsVisible && w != dialog)
                .OrderByDescending(w => w.IsActive)
                .FirstOrDefault();

            if (owner != null)
                dialog.Owner = owner;
        }

        private void PlayOpenAnimation()
        {
            Opacity = 0;
            var easing = new BackEase { Amplitude = 0.2, EasingMode = EasingMode.EaseOut };
            BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(150)));

            if (card.RenderTransform is ScaleTransform scale)
            {
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(220)) { EasingFunction = easing });
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(220)) { EasingFunction = easing });
            }
        }
    }
}
