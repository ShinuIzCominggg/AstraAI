using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfColor = System.Windows.Media.Color;
using WpfCursors = System.Windows.Input.Cursors;
using WpfPoint = System.Windows.Point;

namespace AstraCosmeris_
{
    internal sealed class AstraContextMenuItem
    {
        public string Header { get; init; } = "";
        public Action Action { get; init; } = () => { };
    }

    internal sealed class AstraContextMenuWindow : Window
    {
        private const double MenuWidth = 188;
        private const double ItemHeight = 36;
        private const double ShellPadding = 28;

        private readonly MainWindow owner;
        private readonly Border chrome;
        private readonly Border hoverBlob;
        private readonly Grid menuGrid;
        private readonly ScaleTransform scale;
        private readonly SkewTransform skew;
        private readonly TranslateTransform translate;
        private readonly List<Border> rows = new();
        private Border? activeRow;
        private DateTime openedAtUtc;
        private double lastBlobY;
        private bool isClosing;

        public AstraContextMenuWindow(MainWindow owner, IReadOnlyList<AstraContextMenuItem> items)
        {
            this.owner = owner;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = WpfBrushes.Transparent;
            ShowInTaskbar = false;
            Topmost = true;
            Owner = owner;
            ResizeMode = ResizeMode.NoResize;
            Focusable = true;
            WindowStartupLocation = WindowStartupLocation.Manual;

            Rect wa = MonitorWorkAreaHelper.GetWorkArea(owner);
            Left = wa.Left;
            Top = wa.Top;
            Width = wa.Width;
            Height = wa.Height;

            var root = new Canvas { Background = WpfBrushes.Transparent };
            root.PreviewMouseDown += Root_PreviewMouseDown;
            Content = root;

            scale = new ScaleTransform(1, 1);
            skew = new SkewTransform(0, 0);
            translate = new TranslateTransform(0, 0);

            var transform = new TransformGroup();
            transform.Children.Add(scale);
            transform.Children.Add(skew);
            transform.Children.Add(translate);

            chrome = new Border
            {
                Width = MenuWidth,
                Background = new SolidColorBrush(WpfColor.FromRgb(253, 248, 226)),
                BorderBrush = new SolidColorBrush(WpfColor.FromRgb(47, 50, 115)),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(5),
                Opacity = 0,
                RenderTransformOrigin = new WpfPoint(0.5, 0.5),
                RenderTransform = transform,
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    BlurRadius = 10,
                    Opacity = 0.3,
                    ShadowDepth = 4
                }
            };

            menuGrid = new Grid { ClipToBounds = true };
            hoverBlob = new Border
            {
                Height = ItemHeight,
                Margin = new Thickness(3, 0, 3, 0),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch,
                VerticalAlignment = System.Windows.VerticalAlignment.Top,
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(WpfColor.FromRgb(220, 230, 247)),
                Opacity = 0,
                IsHitTestVisible = false,
                RenderTransform = new TranslateTransform(0, 0)
            };
            menuGrid.Children.Add(hoverBlob);
            chrome.MouseLeave += (_, _) => FadeHoverBlob();

            var stack = new StackPanel();
            foreach (AstraContextMenuItem item in items)
                stack.Children.Add(CreateRow(item));

            menuGrid.Children.Add(stack);
            chrome.Child = menuGrid;
            root.Children.Add(chrome);

            double menuHeight = (ItemHeight * items.Count) + 10;
            WpfPoint target = GetTargetTopLeft(wa, menuHeight);
            Canvas.SetLeft(chrome, target.X - wa.Left);
            Canvas.SetTop(chrome, target.Y - wa.Top);

            Loaded += (_, _) =>
            {
                openedAtUtc = DateTime.UtcNow;
                Activate();
                Focus();
                PlayOpenAnimation(wa, target, menuHeight);

                var focusGuard = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(360) };
                focusGuard.Tick += (_, _) =>
                {
                    focusGuard.Stop();
                    Deactivated += ContextMenu_Deactivated;
                };
                focusGuard.Start();
            };
            KeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    CloseWithAnimation(null);
                }
            };
        }

        private Border CreateRow(AstraContextMenuItem item)
        {
            var text = new TextBlock
            {
                Text = LanguageManager.TranslateLiteral(item.Header),
                Foreground = new SolidColorBrush(WpfColor.FromRgb(47, 50, 115)),
                FontWeight = FontWeights.Bold,
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center
            };

            var row = new Border
            {
                Height = ItemHeight,
                Background = WpfBrushes.Transparent,
                Padding = new Thickness(12, 0, 10, 0),
                Cursor = WpfCursors.Hand,
                Child = text
            };

            rows.Add(row);

            row.MouseEnter += (_, _) => MoveHoverBlob(row);
            row.MouseMove += (_, _) =>
            {
                if (!ReferenceEquals(activeRow, row))
                    MoveHoverBlob(row);
            };
            row.PreviewMouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                CloseWithAnimation(item.Action);
            };

            return row;
        }

        private void MoveHoverBlob(Border row)
        {
            if (hoverBlob.RenderTransform is not TranslateTransform blobSlide) return;

            activeRow = row;
            menuGrid.UpdateLayout();

            double targetY;
            try
            {
                targetY = row.TranslatePoint(new WpfPoint(0, 0), menuGrid).Y;
            }
            catch (InvalidOperationException)
            {
                int fallbackIndex = Math.Max(0, rows.IndexOf(row));
                targetY = fallbackIndex * ItemHeight;
            }

            targetY = Math.Clamp(targetY, 0, Math.Max(0, menuGrid.ActualHeight - ItemHeight));
            double distance = Math.Abs(targetY - lastBlobY);
            lastBlobY = targetY;
            int durationMs = distance > ItemHeight * 1.6 ? 135 : 185;
            var easing = new SineEase { EasingMode = EasingMode.EaseOut };
            blobSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(targetY, TimeSpan.FromMilliseconds(durationMs))
            {
                EasingFunction = easing
            });
            hoverBlob.BeginAnimation(OpacityProperty, new DoubleAnimation(0.96, TimeSpan.FromMilliseconds(90))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            });
        }

        private void FadeHoverBlob()
        {
            activeRow = null;
            hoverBlob.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            });
        }

        private void ContextMenu_Deactivated(object? sender, EventArgs e)
        {
            if (isClosing) return;
            if ((DateTime.UtcNow - openedAtUtc).TotalMilliseconds < 360) return;
            CloseWithAnimation(null);
        }

        private WpfPoint GetTargetTopLeft(Rect wa, double menuHeight)
        {
            double astraWidth = owner.ActualWidth > 0 ? owner.ActualWidth : owner.Width;
            double astraHeight = owner.ActualHeight > 0 ? owner.ActualHeight : owner.Height;

            double x = owner.Left + astraWidth - 18;
            if (x + MenuWidth + ShellPadding > wa.Right)
                x = owner.Left - MenuWidth + 18;

            double y = owner.Top + Math.Min(42, astraHeight * 0.25);
            x = Math.Clamp(x, wa.Left + ShellPadding, wa.Right - MenuWidth - ShellPadding);
            y = Math.Clamp(y, wa.Top + ShellPadding, wa.Bottom - menuHeight - ShellPadding);

            return new WpfPoint(x, y);
        }

        private void PlayOpenAnimation(Rect wa, WpfPoint target, double menuHeight)
        {
            WpfPoint astraCenter = GetAstraCenter();
            WpfPoint menuCenter = new WpfPoint(target.X + MenuWidth / 2, target.Y + menuHeight / 2);
            Vector delta = astraCenter - menuCenter;

            chrome.BeginAnimation(OpacityProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            skew.BeginAnimation(SkewTransform.AngleXProperty, null);
            translate.BeginAnimation(TranslateTransform.XProperty, null);
            translate.BeginAnimation(TranslateTransform.YProperty, null);

            chrome.Opacity = 0;
            scale.ScaleX = 0.18;
            scale.ScaleY = 0.06;
            skew.AngleX = Math.Clamp(delta.X / 32, -12, 12);
            translate.X = delta.X;
            translate.Y = delta.Y;

            var flyEase = new CubicEase { EasingMode = EasingMode.EaseOut };
            var bloomEase = new BackEase { Amplitude = 0.18, EasingMode = EasingMode.EaseOut };

            chrome.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(170)));
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(320)) { EasingFunction = bloomEase });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(340)) { EasingFunction = bloomEase });
            skew.BeginAnimation(SkewTransform.AngleXProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(260)) { EasingFunction = flyEase });
            translate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(360)) { EasingFunction = flyEase });
            translate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(360)) { EasingFunction = flyEase });
        }

        private void CloseWithAnimation(Action? action)
        {
            if (isClosing) return;
            isClosing = true;

            WpfPoint astraCenter = GetAstraCenter();
            WpfPoint menuCenter = new WpfPoint(
                Left + Canvas.GetLeft(chrome) + MenuWidth / 2,
                Top + Canvas.GetTop(chrome) + chrome.ActualHeight / 2);
            Vector delta = astraCenter - menuCenter;

            var easeIn = new CubicEase { EasingMode = EasingMode.EaseIn };
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(170))
            {
                BeginTime = TimeSpan.FromMilliseconds(40),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };

            bool actionStarted = false;
            void InvokeActionOnce()
            {
                if (actionStarted || action == null) return;
                actionStarted = true;

                Topmost = false;
                IsHitTestVisible = false;
                action.Invoke();
            }

            if (action != null)
            {
                var actionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(85) };
                actionTimer.Tick += (_, _) =>
                {
                    actionTimer.Stop();
                    try
                    {
                        InvokeActionOnce();
                    }
                    catch (Exception ex)
                    {
                        App.LogException(ex);
                        AstraDialogWindow.ShowMessage("Menu bị vấp", "Tớ đã ghi lỗi vào crash.log. Thử lại sau khi tớ sửa nhé.");
                    }
                };
                actionTimer.Start();
            }

            fade.Completed += (_, _) =>
            {
                try
                {
                    InvokeActionOnce();
                }
                catch (Exception ex)
                {
                    App.LogException(ex);
                    AstraDialogWindow.ShowMessage("Menu bị vấp", "Tớ đã ghi lỗi vào crash.log. Thử lại sau khi tớ sửa nhé.");
                }
                finally
                {
                    Close();
                }
            };

            chrome.BeginAnimation(OpacityProperty, fade);
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.18, TimeSpan.FromMilliseconds(230)) { EasingFunction = easeIn });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.06, TimeSpan.FromMilliseconds(230)) { EasingFunction = easeIn });
            skew.BeginAnimation(SkewTransform.AngleXProperty, new DoubleAnimation(Math.Clamp(delta.X / 32, -12, 12), TimeSpan.FromMilliseconds(210)) { EasingFunction = easeIn });
            translate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(delta.X, TimeSpan.FromMilliseconds(250)) { EasingFunction = easeIn });
            translate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(delta.Y, TimeSpan.FromMilliseconds(250)) { EasingFunction = easeIn });
        }

        private WpfPoint GetAstraCenter()
        {
            double astraWidth = owner.ActualWidth > 0 ? owner.ActualWidth : owner.Width;
            double astraHeight = owner.ActualHeight > 0 ? owner.ActualHeight : owner.Height;

            return new WpfPoint(
                owner.Left + astraWidth / 2,
                owner.Top + astraHeight / 2);
        }

        private void Root_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is DependencyObject source && IsInsideChrome(source))
                return;

            if (!isClosing)
            {
                e.Handled = true;
                CloseWithAnimation(null);
            }
        }

        private bool IsInsideChrome(DependencyObject source)
        {
            DependencyObject? current = source;
            while (current != null)
            {
                if (ReferenceEquals(current, chrome))
                    return true;

                current = current switch
                {
                    FrameworkContentElement content => content.Parent,
                    _ => GetVisualOrLogicalParent(current)
                };
            }

            return false;
        }

        private static DependencyObject? GetVisualOrLogicalParent(DependencyObject source)
        {
            try
            {
                DependencyObject? visualParent = VisualTreeHelper.GetParent(source);
                if (visualParent != null)
                    return visualParent;
            }
            catch (InvalidOperationException)
            {
            }

            return LogicalTreeHelper.GetParent(source);
        }
    }
}
