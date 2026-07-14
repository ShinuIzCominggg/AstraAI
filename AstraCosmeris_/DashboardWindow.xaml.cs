using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace AstraCosmeris_
{
    public partial class DashboardWindow : Window
    {
        private DispatcherTimer clockTimer;
        private UcCalendar? viewCalendar;
        private UcNotes? viewNotes;
        private UcTasks? viewTasks;
        private UcCanvas? viewCanvas;
        private bool isAnimating = false;
        private bool isSidebarVisible = true;
        private DispatcherTimer? sidebarTimer;

        public DashboardWindow()
        {
            InitializeComponent();
            ApplyDashboardDesign();

            // Gọi hàm thay đồ ngay lúc khởi tạo
            RefreshOutfit();

            clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            clockTimer.Tick += (s, e) => ClockText.Text = DateTime.Now.ToString("HH:mm");
            clockTimer.Start();
            IsVisibleChanged += DashboardWindow_IsVisibleChanged;

            viewCalendar = new UcCalendar();
            MainContent.Content = viewCalendar;
            RenderAstraHelpArc();
        }

        private void ApplyDashboardDesign()
        {
            bool useClassic = DataManager.NormalizeUiDesign(DataManager.Data.UiConfig.DashboardDesign) == "Classic";
            ModernNavGrid.Visibility = useClassic ? Visibility.Collapsed : Visibility.Visible;
            ClassicNavGrid.Visibility = useClassic ? Visibility.Visible : Visibility.Collapsed;
            Canvas.SetTop(AstraImage, useClassic ? 404 : 382);
            Canvas.SetTop(BtnDashboardTomato, useClassic ? 556 : 538);
        }

        // 👉 TÁCH RIÊNG HÀM THAY ĐỒ RA ĐỂ GỌI TỪ BÊN NGOÀI
        public void RefreshOutfit()
        {
            string state = "sitting";
            string outfit = AssetPathHelper.NormalizeOutfit(DataManager.Data.CurrentOutfit);

            if (string.IsNullOrEmpty(outfit) || outfit == "Default")
            {
                AstraImage.Source = AssetPathHelper.LoadBitmap($"{state}/{state}.png", 360);
            }
            else
            {
                AstraImage.Source = AssetPathHelper.LoadBitmap($"{state}/wardrobe/{outfit}/{state}_{outfit}.png", 360)
                    ?? AssetPathHelper.LoadBitmap($"{state}/{state}.png", 360);
            }
        }

        public void ToggleSidebar()
        {
            isSidebarVisible = !isSidebarVisible;
            AnimateSidebarWidth(isSidebarVisible ? 350 : 0);
        }

        private void AnimateSidebarWidth(double targetWidth)
        {
            sidebarTimer?.Stop();

            double startWidth = SidebarColumn.ActualWidth;
            DateTime startedAt = DateTime.Now;
            TimeSpan duration = TimeSpan.FromMilliseconds(260);
            var easing = new CubicEase { EasingMode = EasingMode.EaseOut };

            if (targetWidth > 0)
                SidebarBorder.Visibility = Visibility.Visible;

            SidebarBorder.BeginAnimation(OpacityProperty, new DoubleAnimation(targetWidth > 0 ? 1 : 0, duration) { EasingFunction = easing });

            sidebarTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            sidebarTimer.Tick += (s, e) =>
            {
                double t = Math.Clamp((DateTime.Now - startedAt).TotalMilliseconds / duration.TotalMilliseconds, 0, 1);
                double eased = 1 - Math.Pow(1 - t, 3);
                double width = startWidth + (targetWidth - startWidth) * eased;
                SidebarColumn.Width = new GridLength(width);

                if (t >= 1)
                {
                    sidebarTimer.Stop();
                    SidebarColumn.Width = new GridLength(targetWidth);
                    if (targetWidth <= 0)
                        SidebarBorder.Visibility = Visibility.Collapsed;
                }
            };
            sidebarTimer.Start();
        }
        public void ToggleFullScreen()
        {
            this.WindowState = this.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private void SwitchTab(System.Windows.Controls.UserControl newView)
        {
            if (isAnimating || MainContent.Content == newView) return;
            isAnimating = true;

            DoubleAnimation fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(130))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };
            fadeOut.Completed += (s, e) =>
            {
                MainContent.Content = newView;
                MainContent.RenderTransform = new TranslateTransform(0, 12);

                DoubleAnimation fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                DoubleAnimation driftIn = new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(260))
                {
                    EasingFunction = new BackEase { Amplitude = 0.22, EasingMode = EasingMode.EaseOut }
                };
                fadeIn.Completed += (s2, e2) => isAnimating = false;
                MainContent.BeginAnimation(OpacityProperty, fadeIn);
                ((TranslateTransform)MainContent.RenderTransform).BeginAnimation(TranslateTransform.YProperty, driftIn);
            };
            MainContent.BeginAnimation(OpacityProperty, fadeOut);
        }

        private void BtnCalendar_Click(object sender, RoutedEventArgs e) => SwitchTab(viewCalendar ??= new UcCalendar());
        private void BtnNotes_Click(object sender, RoutedEventArgs e) => SwitchTab(viewNotes ??= new UcNotes());
        private void BtnTasks_Click(object sender, RoutedEventArgs e) => SwitchTab(viewTasks ??= new UcTasks());
        private void BtnCanvas_Click(object sender, RoutedEventArgs e) => SwitchTab(viewCanvas ??= new UcCanvas(this));

        private void AstraHelpButton_Click(object sender, RoutedEventArgs e)
        {
            ShowAstraHelp(e);
        }

        private void Window_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            System.Windows.Point point = e.GetPosition(AstraSeatLayer);
            bool insideSeatedAstra = point.X >= 0 &&
                                     point.X <= AstraSeatLayer.ActualWidth &&
                                     point.Y >= 405 &&
                                     point.Y <= AstraSeatLayer.ActualHeight;

            if (!insideSeatedAstra)
                return;

            System.Windows.Point tomatoPoint = e.GetPosition(BtnDashboardTomato);
            bool insideTomato = tomatoPoint.X >= 0 &&
                                tomatoPoint.X <= BtnDashboardTomato.ActualWidth &&
                                tomatoPoint.Y >= 0 &&
                                tomatoPoint.Y <= BtnDashboardTomato.ActualHeight;
            if (!insideTomato)
                ShowAstraHelp(e);
        }

        private void ShowAstraHelp(RoutedEventArgs e)
        {
            e.Handled = true;
            (string topic, string key, string fallback) = MainContent.Content switch
            {
                UcNotes => ("dashboard-notes", "help.notes", "Notes are quick scraps of information. Press + to make one, edit it directly, or drag its card out of Dashboard to keep it floating on the desktop."),
                UcTasks => ("dashboard-tasks", "help.dashboard.tasks", "Tasks dated for this week appear here. Today and tomorrow are treated as urgent, while the remaining days stay in Upcoming."),
                UcCanvas => ("dashboard-canvas", "help.dashboard.canvas", "Canvas is a free space for brainstorming, sketching relationships, and turning an idea into something you can see."),
                _ => ("dashboard-calendar", "help.dashboard.calendar", "Click a day to add tasks or events. Existing plans appear as dots; click the month and year to jump, or choose the tomato to start Pomodoro.")
            };

            string message = LanguageManager.T(key, fallback);

            MainWindow? main = System.Windows.Application.Current.Windows.OfType<MainWindow>().FirstOrDefault();
            if (main != null)
                GuidanceManager.ShowPageHelp(topic, main, message);
        }

        private void RenderAstraHelpArc()
        {
            AstraHelpPromptText.Text = LanguageManager.TranslateLiteral("Click on Astra to ask for help");
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            var mainWindow = System.Windows.Application.Current.Windows.OfType<MainWindow>().FirstOrDefault();
            if (mainWindow != null) mainWindow.CloseExclusiveWindow();
            else this.Hide();
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!CanStartWindowDrag(e))
                return;

            this.DragMove();
        }

        private bool CanStartWindowDrag(MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left || e.ButtonState != MouseButtonState.Pressed)
                return false;

            if (MainContent.Content is UcCanvas && IsPointInside(MainContent, e.GetPosition(MainContent)))
                return false;

            DependencyObject? source = Mouse.DirectlyOver as DependencyObject ?? e.OriginalSource as DependencyObject;
            if (IsInsideCanvas(source) || IsInteractiveElement(source))
                return false;

            return true;
        }

        private static bool IsPointInside(FrameworkElement element, System.Windows.Point point)
        {
            return point.X >= 0 &&
                   point.Y >= 0 &&
                   point.X <= element.ActualWidth &&
                   point.Y <= element.ActualHeight;
        }

        private static bool IsInteractiveElement(DependencyObject? source)
        {
            while (source != null)
            {
                if (source is System.Windows.Controls.Primitives.ButtonBase ||
                    source is System.Windows.Controls.TextBox ||
                    source is System.Windows.Controls.PasswordBox ||
                    source is System.Windows.Controls.Slider ||
                    source is System.Windows.Controls.ComboBox ||
                    source is System.Windows.Controls.ListBox ||
                    source is System.Windows.Controls.Primitives.ScrollBar ||
                    source is System.Windows.Controls.ScrollViewer ||
                    source is System.Windows.Controls.InkCanvas)
                {
                    return true;
                }

                source = GetParentObject(source);
            }

            return false;
        }

        private static bool IsInsideCanvas(DependencyObject? source)
        {
            while (source != null)
            {
                if (source is UcCanvas) return true;
                source = GetParentObject(source);
            }

            return false;
        }

        private static DependencyObject? GetParentObject(DependencyObject source)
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

            if (source is FrameworkElement element)
                return element.Parent ?? element.TemplatedParent as DependencyObject;

            if (source is FrameworkContentElement contentElement)
                return contentElement.Parent;

            return LogicalTreeHelper.GetParent(source);
        }

        private void BtnPomodoroSetup_Click(object sender, RoutedEventArgs e)
        {
            var mainWindow = System.Windows.Application.Current.Windows.OfType<MainWindow>().FirstOrDefault();

            if (mainWindow != null && mainWindow.isFocusMode) return;
            if (System.Windows.Application.Current.Windows.OfType<PomodoroManagerWindow>().Any(window => window.IsVisible)) return;

            if (mainWindow != null)
            {
                mainWindow.OpenPomodoroManager();
            }
        }

        private void DashboardWindow_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (IsVisible)
            {
                ClockText.Text = DateTime.Now.ToString("HH:mm");
                clockTimer.Start();
            }
            else
            {
                clockTimer.Stop();
                sidebarTimer?.Stop();
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            clockTimer.Stop();
            sidebarTimer?.Stop();
            MainContent.Content = null;
            AstraImage.Source = null;
            viewCalendar = null;
            viewNotes = null;
            viewTasks = null;
            viewCanvas = null;
            MemoryOptimizer.TrimSoon();
            base.OnClosed(e);
        }
    }
}
