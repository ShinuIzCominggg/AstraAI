using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace AstraCosmeris_
{
    public enum SpeechBubbleKind
    {
        RandomThought = 0,
        Thinking = 1,
        Response = 2
    }

    internal static class SpeechBubbleStackManager
    {
        private const double BubbleGap = 10;
        private static readonly Dictionary<MainWindow, List<SpeechBubble>> AttachedBubbles = new();

        public static bool HasImportantBubble(MainWindow parent)
        {
            return AttachedBubbles.TryGetValue(parent, out List<SpeechBubble>? bubbles) &&
                   bubbles.Any(bubble => !bubble.IsClosing && bubble.Kind != SpeechBubbleKind.RandomThought);
        }

        public static bool IsAstraVisibleOnScreen(MainWindow parent)
        {
            if (!parent.IsLoaded ||
                !parent.IsVisible ||
                parent.Visibility != Visibility.Visible ||
                parent.WindowState == System.Windows.WindowState.Minimized ||
                parent.Opacity <= 0.01)
            {
                return false;
            }

            double width = parent.ActualWidth > 0 ? parent.ActualWidth : parent.Width;
            double height = parent.ActualHeight > 0 ? parent.ActualHeight : parent.Height;
            if (!double.IsFinite(parent.Left) ||
                !double.IsFinite(parent.Top) ||
                !double.IsFinite(width) ||
                !double.IsFinite(height) ||
                width <= 1 ||
                height <= 1)
            {
                return false;
            }

            Rect visibleBounds = new Rect(parent.Left, parent.Top, width, height);
            visibleBounds.Intersect(MonitorWorkAreaHelper.GetWorkArea(parent));
            return !visibleBounds.IsEmpty && visibleBounds.Width > 1 && visibleBounds.Height > 1;
        }

        public static bool Register(SpeechBubble bubble)
        {
            MainWindow parent = bubble.ParentPet;
            if (!IsAstraVisibleOnScreen(parent))
                return false;

            if (!AttachedBubbles.TryGetValue(parent, out List<SpeechBubble>? bubbles))
            {
                bubbles = new List<SpeechBubble>();
                AttachedBubbles[parent] = bubbles;
            }

            if (bubble.Kind == SpeechBubbleKind.RandomThought &&
                bubbles.Any(item => !item.IsClosing && item.Kind != SpeechBubbleKind.RandomThought))
            {
                return false;
            }

            if (bubble.Kind != SpeechBubbleKind.RandomThought)
            {
                foreach (SpeechBubble randomThought in bubbles
                             .Where(item => !item.IsClosing && item.Kind == SpeechBubbleKind.RandomThought)
                             .ToList())
                {
                    randomThought.CloseBubble(keepState: true);
                }

                if (!AttachedBubbles.TryGetValue(parent, out bubbles))
                {
                    bubbles = new List<SpeechBubble>();
                    AttachedBubbles[parent] = bubbles;
                }
            }

            if (!bubbles.Contains(bubble))
                bubbles.Add(bubble);

            Reflow(parent);
            return true;
        }

        public static void Unregister(SpeechBubble bubble)
        {
            MainWindow parent = bubble.ParentPet;
            if (!AttachedBubbles.TryGetValue(parent, out List<SpeechBubble>? bubbles))
                return;

            bubbles.Remove(bubble);
            if (bubbles.Count == 0)
                AttachedBubbles.Remove(parent);
            else
                Reflow(parent);
        }

        public static void Reflow(MainWindow parent)
        {
            if (!IsAstraVisibleOnScreen(parent))
                return;

            if (!AttachedBubbles.TryGetValue(parent, out List<SpeechBubble>? bubbles))
                return;

            List<SpeechBubble> ordered = bubbles
                .Where(bubble => !bubble.IsClosing && !bubble.IsDetached && bubble.IsLoaded)
                .OrderByDescending(bubble => bubble.CreationSequence)
                .ToList();
            if (ordered.Count == 0)
                return;

            foreach (SpeechBubble bubble in ordered)
                bubble.UpdateLayout();

            Rect workArea = MonitorWorkAreaHelper.GetWorkArea(parent);
            double parentWidth = parent.ActualWidth > 0 ? parent.ActualWidth : parent.Width;
            double totalWidth = ordered.Sum(GetBubbleWidth) + BubbleGap * Math.Max(0, ordered.Count - 1);
            double leftAnchor = parent.Left + 40;
            double rightAnchor = parent.Left + parentWidth - 40;
            double leftAvailable = Math.Max(0, leftAnchor - workArea.Left);
            double rightAvailable = Math.Max(0, workArea.Right - rightAnchor);
            bool stackToLeft = leftAvailable >= totalWidth || leftAvailable >= rightAvailable;
            double cursor = stackToLeft ? leftAnchor : rightAnchor;

            foreach (SpeechBubble bubble in ordered)
            {
                double width = GetBubbleWidth(bubble);
                double height = GetBubbleHeight(bubble);
                double x = stackToLeft ? cursor - width : cursor;
                double y = parent.Top - 10;

                x = Math.Clamp(x, workArea.Left, Math.Max(workArea.Left, workArea.Right - width));
                y = Math.Clamp(y, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - height));
                bubble.SetAttachedPosition(x, y);

                cursor = stackToLeft ? x - BubbleGap : x + width + BubbleGap;
            }
        }

        private static double GetBubbleWidth(SpeechBubble bubble)
        {
            double width = bubble.ActualWidth;
            if (width <= 0)
            {
                bubble.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
                width = bubble.DesiredSize.Width;
            }

            return Math.Max(180, width);
        }

        private static double GetBubbleHeight(SpeechBubble bubble)
        {
            double height = bubble.ActualHeight;
            if (height <= 0)
            {
                bubble.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
                height = bubble.DesiredSize.Height;
            }

            return Math.Max(180, height);
        }
    }

    public partial class SpeechBubble : Window
    {
        private static long nextCreationSequence;
        private readonly int lifetimeMs;
        private DispatcherTimer? closeTimer;
        private DispatcherTimer? followTimer;
        private readonly MainWindow parentPet;
        private bool isPinned;
        private bool isDetached;
        private bool isClosing;
        private bool isRegistered;

        internal MainWindow ParentPet => parentPet;
        internal long CreationSequence { get; } = ++nextCreationSequence;
        internal SpeechBubbleKind Kind { get; }
        internal bool IsClosing => isClosing;
        internal bool IsDetached => isDetached;

        public SpeechBubble(
            string text,
            MainWindow parent,
            int durationMs = 3000,
            SpeechBubbleKind kind = SpeechBubbleKind.Response)
        {
            InitializeComponent();
            MessageText.Text = text;
            parentPet = parent;
            lifetimeMs = Math.Max(0, durationMs);
            Kind = kind;

            BtnPin.Content = LanguageManager.TranslateLiteral("📌 Pin");
            BtnDetach.Content = LanguageManager.TranslateLiteral("🔗 Detach");
            Loaded += SpeechBubble_Loaded;
        }

        public static bool TryShowRandomThought(string text, MainWindow parent, int durationMs = 4000)
        {
            if (SpeechBubbleStackManager.HasImportantBubble(parent) ||
                !SpeechBubbleStackManager.IsAstraVisibleOnScreen(parent))
                return false;

            return ShowAttached(text, parent, durationMs, SpeechBubbleKind.RandomThought) != null;
        }

        public static SpeechBubble? ShowAttached(
            string text,
            MainWindow parent,
            int durationMs = 3000,
            SpeechBubbleKind kind = SpeechBubbleKind.Response)
        {
            if (!SpeechBubbleStackManager.IsAstraVisibleOnScreen(parent))
                return null;

            var bubble = new SpeechBubble(text, parent, durationMs, kind);
            bubble.Show();
            return bubble;
        }

        private void SpeechBubble_Loaded(object sender, RoutedEventArgs e)
        {
            isRegistered = SpeechBubbleStackManager.Register(this);
            if (!isRegistered)
            {
                Close();
                return;
            }

            followTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
            followTimer.Tick += FollowTimer_Tick;
            followTimer.Start();

            if (!isPinned)
                StartLifetime();

            PlayOpenAnimation();
            SpeechBubbleStackManager.Reflow(parentPet);
        }

        private void PlayOpenAnimation()
        {
            Opacity = 0;
            var easing = new BackEase { Amplitude = 0.22, EasingMode = EasingMode.EaseOut };
            BubbleRoot.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
            ((ScaleTransform)BubbleRoot.RenderTransform).BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.9, 1, TimeSpan.FromMilliseconds(240)) { EasingFunction = easing });
            ((ScaleTransform)BubbleRoot.RenderTransform).BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.9, 1, TimeSpan.FromMilliseconds(240)) { EasingFunction = easing });
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
        }

        private void StartLifetime()
        {
            closeTimer?.Stop();
            closeTimer = null;
            if (lifetimeMs <= 0 || isPinned)
                return;

            closeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(lifetimeMs) };
            closeTimer.Tick += CloseTimer_Tick;
            closeTimer.Start();
        }

        private void FollowTimer_Tick(object? sender, EventArgs e)
        {
            if (isDetached || isClosing)
                return;

            if (!SpeechBubbleStackManager.IsAstraVisibleOnScreen(parentPet))
            {
                if (IsVisible)
                    Hide();
                return;
            }

            if (!IsVisible)
                Show();

            SpeechBubbleStackManager.Reflow(parentPet);
        }

        internal void SetAttachedPosition(double left, double top)
        {
            if (isDetached || isClosing)
                return;

            Left = left;
            Top = top;
        }

        private void CloseTimer_Tick(object? sender, EventArgs e)
        {
            closeTimer?.Stop();
            if (!isPinned)
                CloseBubble();
        }

        public void CloseBubble(bool keepState = false)
        {
            if (isClosing) return;
            isClosing = true;
            followTimer?.Stop();
            closeTimer?.Stop();

            if (isRegistered)
            {
                isRegistered = false;
                SpeechBubbleStackManager.Unregister(this);
            }

            if (!keepState && !SpeechBubbleStackManager.HasImportantBubble(parentPet))
                parentPet.ChangeState(PetState.Idle);

            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(160))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };
            var scale = new DoubleAnimation(0.94, TimeSpan.FromMilliseconds(160))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };
            fade.Completed += (_, _) => Close();
            BeginAnimation(OpacityProperty, fade);
            ((ScaleTransform)BubbleRoot.RenderTransform).BeginAnimation(ScaleTransform.ScaleXProperty, scale);
            ((ScaleTransform)BubbleRoot.RenderTransform).BeginAnimation(ScaleTransform.ScaleYProperty, scale);
        }

        private void Grid_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e) => MenuPanel.Visibility = Visibility.Visible;
        private void Grid_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e) => MenuPanel.Visibility = Visibility.Collapsed;

        private void Grid_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (isDetached && e.ChangedButton == MouseButton.Left)
                DragMove();
        }

        private void BtnPin_Click(object sender, RoutedEventArgs e)
        {
            isPinned = !isPinned;
            BtnPin.Content = LanguageManager.TranslateLiteral(isPinned ? "📌 Unpin" : "📌 Pin");
            BtnPin.Foreground = isPinned ? new SolidColorBrush(Colors.Red) : new SolidColorBrush(Colors.Black);

            closeTimer?.Stop();
            if (!isPinned)
                StartLifetime();
        }

        private void BtnDetach_Click(object sender, RoutedEventArgs e)
        {
            if (!isDetached)
            {
                isDetached = true;
                if (isRegistered)
                {
                    isRegistered = false;
                    SpeechBubbleStackManager.Unregister(this);
                }
            }
            else
            {
                isDetached = false;
                isRegistered = SpeechBubbleStackManager.Register(this);
                if (!isRegistered)
                    isDetached = true;
            }

            BtnDetach.Content = LanguageManager.TranslateLiteral(isDetached ? "🔗 Attach" : "🔗 Detach");
            BtnDetach.Foreground = isDetached ? new SolidColorBrush(Colors.Blue) : new SolidColorBrush(Colors.Black);
            if (!isDetached)
                SpeechBubbleStackManager.Reflow(parentPet);
        }

        public void ShowMessage(string text)
        {
            MessageText.Text = text;
            if (isDetached || SpeechBubbleStackManager.IsAstraVisibleOnScreen(parentPet))
                Show();
        }

        protected override void OnClosed(EventArgs e)
        {
            followTimer?.Stop();
            closeTimer?.Stop();
            if (isRegistered)
            {
                isRegistered = false;
                SpeechBubbleStackManager.Unregister(this);
            }

            MemoryOptimizer.TrimSoon();
            base.OnClosed(e);
        }
    }
}
