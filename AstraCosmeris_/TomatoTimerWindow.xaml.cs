using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace AstraCosmeris_
{
    public partial class TomatoTimerWindow : Window
    {
        public bool forceClose = false;
        private int workSeconds, breakSeconds, currentSeconds;
        private bool isWorking = true;
        private bool isPaused = false;

        private DispatcherTimer timer;
        private DispatcherTimer shakeTimer;
        private Random rand = new Random();
        private readonly string sessionId;

        private bool _isDragging = false;
        private System.Windows.Point _clickPosition;

        public TomatoTimerWindow(int w, int b, FocusAstraWindow? focusWin, MainWindow main, string? existingSessionId = null)
        {
            InitializeComponent();
            workSeconds = (w == -1) ? 1 : (w * 60);
            breakSeconds = b * 60;
            currentSeconds = workSeconds;
            sessionId = string.IsNullOrWhiteSpace(existingSessionId)
                ? DataManager.StartPomodoroSession("Pomodoro", Math.Max(1, w == -1 ? 1 : w), "manual")
                : existingSessionId;

            this.Left = main.Left - 240;
            this.Top = main.Top + 20;

            timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromSeconds(1) };
            timer.Tick += Timer_Tick!;
            timer.Start();

            shakeTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(50) };
            shakeTimer.Tick += ShakeTimer_Tick!;
            shakeTimer.Start();

            UpdateText();
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (!forceClose) e.Cancel = true;
            else { timer?.Stop(); shakeTimer?.Stop(); }
            base.OnClosing(e);
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            if (isPaused) return;
            currentSeconds--;
            UpdateText();

            // KHI HẾT GIỜ
            if (currentSeconds <= 0)
            {
                isPaused = true; // Tạm dừng để chờ lệnh
                timer.Stop();
                shakeTimer.Stop();

                // NẾU LÀ TIMER ĐỘC LẬP TỪ SPOTLIGHT (breakSeconds == 0)
                if (breakSeconds == 0)
                {
                    DataManager.CompletePomodoroSession(sessionId);
                    new AstraNotificationWindow("⏰ Hết giờ rồiii!", "Đồng hồ hẹn giờ của cậu đã đếm xong!").Show();
                    this.Close();
                    return;
                }

                string title = isWorking
                    ? LanguageManager.T("runtime.timer.pomodoro_done.title", "🍅 Pomodoro complete!")
                    : LanguageManager.T("runtime.timer.break_done.title", "☕ Break complete!");
                string msg = isWorking
                    ? LanguageManager.T("runtime.timer.pomodoro_done.body", "Great work! Take a break or continue for 5 more minutes?")
                    : LanguageManager.T("runtime.timer.break_done.body", "Break time is over. Let's get back to work!");

                var notif = new AstraNotificationWindow(
                    title: title,
                    message: msg,
                    btn1Text: LanguageManager.T("runtime.timer.more", "5 more minutes"),
                    action1: () => {
                        currentSeconds += 300; // Cộng 5 phút
                        isPaused = false;
                        timer.Start();
                        shakeTimer.Start();
                    },
                    btn2Text: isWorking
                        ? LanguageManager.T("runtime.timer.break", "Take a break")
                        : LanguageManager.T("runtime.timer.work", "Work"),
                    action2: () => {
                        isWorking = !isWorking;
                        currentSeconds = isWorking ? workSeconds : breakSeconds;
                        TxtStatus.Text = isWorking
                            ? LanguageManager.T("runtime.timer.status.work", "WORKING")
                            : LanguageManager.T("runtime.timer.status.break", "BREAK");
                        TxtStatus.Foreground = isWorking ? System.Windows.Media.Brushes.White : System.Windows.Media.Brushes.LightGreen;
                        isPaused = false;
                        timer.Start();
                        shakeTimer.Start();

                        // Track Report
                        if (!isWorking)
                        {
                            DataManager.CompletePomodoroSession(sessionId);
                            string today = DateTime.Now.ToString("yyyy-MM-dd");
                            if (!DataManager.Data.Stats.ContainsKey(today)) DataManager.Data.Stats[today] = new DailyStat();
                            DataManager.Data.Stats[today].PomodorosCompleted++;
                            DataManager.Data.Stats[today].UpdatedAt = DateTime.Now;
                            DataManager.SaveData();
                        }
                    }
                );
                notif.Show();
            }
        }

        private void ShakeTimer_Tick(object sender, EventArgs e)
        {
            if (currentSeconds > 30 || currentSeconds <= 0 || isPaused) { TomatoRotation.Angle = 0; return; }
            double intensity = (30 - currentSeconds) * 1.5;
            TomatoRotation.Angle = (rand.NextDouble() * 2 - 1) * intensity;
        }

        private void UpdateText() => TxtTimer.Text = TimeSpan.FromSeconds(Math.Max(currentSeconds, 0)).ToString(@"mm\:ss");

        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                if (e.ClickCount == 2 && isWorking)
                {
                    isPaused = !isPaused;
                    TxtStatus.Text = isPaused
                        ? LanguageManager.T("runtime.timer.status.paused", "PAUSED")
                        : LanguageManager.T("runtime.timer.status.work", "WORKING");
                }
                else if (e.ClickCount != 2)
                {
                    _isDragging = true;
                    _clickPosition = e.GetPosition(this);
                    RootGrid.CaptureMouse();
                }
            }
        }

        protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
        {
            this.Close(); // Click chuột phải vào quả cà chua là tắt luôn
        }

        private void Window_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (!_isDragging) return;

            System.Windows.Point physical = PointToScreen(e.GetPosition(this));
            System.Windows.Point logical = MonitorWorkAreaHelper.ScreenPixelsToWpf(this, physical.X, physical.Y);
            this.Left = logical.X - _clickPosition.X;
            this.Top = logical.Y - _clickPosition.Y;
        }
        private void Window_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e) { if (_isDragging) { _isDragging = false; RootGrid.ReleaseMouseCapture(); } }
    }
}
