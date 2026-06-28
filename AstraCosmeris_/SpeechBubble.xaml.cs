using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace AstraCosmeris_
{
    public partial class SpeechBubble : Window
    {
        private DispatcherTimer? closeTimer;
        private DispatcherTimer? followTimer;
        private MainWindow parentPet;

        private bool isPinned = false;
        private bool isDetached = false;
        private bool isClosing = false;

        public SpeechBubble(string text, MainWindow parent, int durationMs = 3000)
        {
            InitializeComponent();
            MessageText.Text = text;
            parentPet = parent;

            followTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            followTimer.Tick += FollowTimer_Tick;
            followTimer.Start();

            closeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(durationMs) };
            closeTimer.Tick += CloseTimer_Tick;
            closeTimer.Start();

            this.UpdateLayout();
            UpdatePosition();

            this.Loaded += (s, e) => PlayOpenAnimation();
        }

        private void PlayOpenAnimation()
        {
            this.Opacity = 0;
            var easing = new BackEase { Amplitude = 0.22, EasingMode = EasingMode.EaseOut };
            BubbleRoot.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
            ((ScaleTransform)BubbleRoot.RenderTransform).BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.9, 1, TimeSpan.FromMilliseconds(240)) { EasingFunction = easing });
            ((ScaleTransform)BubbleRoot.RenderTransform).BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.9, 1, TimeSpan.FromMilliseconds(240)) { EasingFunction = easing });
            this.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
        }

        private void FollowTimer_Tick(object? sender, EventArgs e) => UpdatePosition();

        private void UpdatePosition()
        {
            if (isDetached) return;

            double petX = parentPet.Left;
            double petY = parentPet.Top;
            double petWidth = parentPet.Width;
            double bubbleWidth = this.ActualWidth;

            double offsetX = 40;
            double offsetY = 10;

            double targetX = petX - bubbleWidth + offsetX;
            double targetY = petY - offsetY;

            if (targetX < 0) targetX = petX + petWidth - offsetX;

            this.Left = targetX;
            this.Top = targetY;
        }

        private void CloseTimer_Tick(object? sender, EventArgs e)
        {
            if (!isPinned) CloseBubble();
        }

        public void CloseBubble(bool keepState = false)
        {
            if (isClosing) return;
            isClosing = true;
            followTimer?.Stop();
            closeTimer?.Stop();
            if (!keepState) parentPet.ChangeState(PetState.Idle);

            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(160))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };
            var scale = new DoubleAnimation(0.94, TimeSpan.FromMilliseconds(160))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };
            fade.Completed += (s, e) => this.Close();
            this.BeginAnimation(OpacityProperty, fade);
            ((ScaleTransform)BubbleRoot.RenderTransform).BeginAnimation(ScaleTransform.ScaleXProperty, scale);
            ((ScaleTransform)BubbleRoot.RenderTransform).BeginAnimation(ScaleTransform.ScaleYProperty, scale);
        }

        private void Grid_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e) => MenuPanel.Visibility = Visibility.Visible;
        private void Grid_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e) => MenuPanel.Visibility = Visibility.Collapsed;

        private void Grid_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (isDetached && e.ChangedButton == System.Windows.Input.MouseButton.Left) this.DragMove();
        }

        private void BtnPin_Click(object sender, RoutedEventArgs e)
        {
            isPinned = !isPinned;
            BtnPin.Content = isPinned ? "📌 Unpin" : "📌 Pin";
            BtnPin.Foreground = isPinned ? new SolidColorBrush(Colors.Red) : new SolidColorBrush(Colors.Black);

            if (!isPinned)
            {
                closeTimer?.Stop();
                closeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
                closeTimer.Tick += CloseTimer_Tick;
                closeTimer.Start();
            }
        }

        private void BtnDetach_Click(object sender, RoutedEventArgs e)
        {
            isDetached = !isDetached;
            BtnDetach.Content = isDetached ? "🔗 Attach" : "🔗 Detach";
            BtnDetach.Foreground = isDetached ? new SolidColorBrush(Colors.Blue) : new SolidColorBrush(Colors.Black);
        }

        public void ShowMessage(string text)
        {
            MessageText.Text = text;
            this.Show();
        }

        protected override void OnClosed(EventArgs e)
        {
            followTimer?.Stop();
            closeTimer?.Stop();
            MemoryOptimizer.TrimSoon();
            base.OnClosed(e);
        }
    }
}
