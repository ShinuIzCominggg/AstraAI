using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace AstraCosmeris_
{
    public partial class PomodoroSetupWindow : Window
    {
        private int workTime = 25;
        private int breakTime = 5;
        private MainWindow parentMain;
        private int easterEggCounter = 0;

        public PomodoroSetupWindow(MainWindow main)
        {
            InitializeComponent();
            parentMain = main;
            UpdateButtonStates();
        }

        private void UpdateButtonStates()
        {
            TxtWork.Text = workTime == -1 ? "1s" : workTime.ToString();
            TxtBreak.Text = breakTime.ToString();

            BtnWorkUp.Foreground = workTime >= 35 ? System.Windows.Media.Brushes.Gray : new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#2F3273"));
            BtnWorkDown.Foreground = workTime <= 15 && workTime > 0 && easterEggCounter < 5 ? System.Windows.Media.Brushes.Gray : new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#2F3273"));
            BtnBreakUp.Foreground = breakTime >= 15 ? System.Windows.Media.Brushes.Gray : new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#2F3273"));
            BtnBreakDown.Foreground = breakTime <= 5 ? System.Windows.Media.Brushes.Gray : new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#2F3273"));
        }

        private void BtnWorkDown_Click(object sender, RoutedEventArgs e)
        {
            if (workTime > 15) { workTime--; easterEggCounter = 0; }
            else { easterEggCounter++; if (easterEggCounter == 5) workTime = 1; else if (easterEggCounter == 10) workTime = -1; }
            UpdateButtonStates();
        }

        private void BtnWorkUp_Click(object sender, RoutedEventArgs e)
        {
            if (workTime < 35) { if (workTime == -1 || workTime == 1) workTime = 15; else workTime++; easterEggCounter = 0; UpdateButtonStates(); }
        }

        private void BtnBreakUp_Click(object sender, RoutedEventArgs e) { if (breakTime < 15) { breakTime++; UpdateButtonStates(); } }
        private void BtnBreakDown_Click(object sender, RoutedEventArgs e) { if (breakTime > 5) { breakTime--; UpdateButtonStates(); } }

        private void Border_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Left) this.DragMove(); }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            parentMain.CloseExclusiveWindow();
        }

        private void BtnHelp_Click(object sender, RoutedEventArgs e)
        {
            GuidanceManager.ShowPageHelp(
                "pomodoro-setup",
                parentMain,
                LanguageManager.T(
                    "help.pomodoro_setup",
                    "Choose a focus length and a break length, then start. Astra will open the working pose, tomato timer, and checklist together."));
        }

        private void BtnStart_Click(object sender, RoutedEventArgs e)
        {
            string workText = workTime == -1 ? "1s" : $"{workTime}p";

            if (AstraDialogWindow.Confirm(
                    LanguageManager.TranslateLiteral("Start Pomodoro?"),
                    LanguageManager.Format("runtime.pomodoro.start.body", "Start Pomodoro with {0} of focus and a {1}-minute break?", workText, breakTime),
                    LanguageManager.TranslateLiteral("Start"),
                    LanguageManager.TranslateLiteral("Not yet")))
            {
                GuidanceManager.OnPomodoroStarted(parentMain);

                // KHÓA NÚT CHỐNG SPAM
                BtnStart.IsEnabled = false;
                BtnStart.Content = LanguageManager.TranslateLiteral("⏳ STARTING...");

                // HIỆU ỨNG BIG BANG (RUNG LẮC 1 GIÂY)
                DispatcherTimer shakeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
                int ticks = 0;
                Random rnd = new Random();

                shakeTimer.Tick += (s, ev) => {
                    ticks++;
                    ShakeRotation.Angle = rnd.Next(-8, 8);
                    ShakeTranslation.X = rnd.Next(-5, 5);
                    ShakeTranslation.Y = rnd.Next(-5, 5);

                    if (ticks >= 25) // Đủ 1 giây (25 * 40ms) thì NỔ!
                    {
                        shakeTimer.Stop();
                        TriggerExplosion();
                    }
                };
                shakeTimer.Start();
            }
        }

        private void TriggerExplosion()
        {
            parentMain.isFocusMode = true;
            parentMain.CloseAllChats();
            parentMain.CloseExclusiveWindow(); // Cửa sổ Setup trượt xuống đáy
            parentMain.Hide(); // Ẩn Astra trong chế độ Focus/Pomodoro theo thiết kế

            // Bắn 3 cửa sổ ra
            FocusAstraWindow focusAstra = new FocusAstraWindow(parentMain);
            focusAstra.Show();
            focusAstra.MenuChecklist_Click(null, null);

            new TomatoTimerWindow(workTime, breakTime, focusAstra, parentMain).Show();
        }
    }
}
