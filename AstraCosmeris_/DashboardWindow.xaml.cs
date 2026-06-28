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
        private UcCalendar viewCalendar = new UcCalendar();
        private UcNotes viewNotes = new UcNotes();
        private UcTasks viewTasks = new UcTasks();
        private UcCanvas viewCanvas;
        private bool isAnimating = false;
        private bool isSidebarVisible = true;
        private DispatcherTimer? sidebarTimer;

        public DashboardWindow()
        {
            InitializeComponent();

            // Gọi hàm thay đồ ngay lúc khởi tạo
            RefreshOutfit();

            clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            clockTimer.Tick += (s, e) => ClockText.Text = DateTime.Now.ToString("HH:mm");
            clockTimer.Start();
            IsVisibleChanged += DashboardWindow_IsVisibleChanged;

            MainContent.Content = viewCalendar;
            viewCanvas = new UcCanvas(this);
        }

        // 👉 TÁCH RIÊNG HÀM THAY ĐỒ RA ĐỂ GỌI TỪ BÊN NGOÀI
        public void RefreshOutfit()
        {
            string state = "sitting";
            string outfit = AssetPathHelper.NormalizeOutfit(DataManager.Data.CurrentOutfit);

            if (string.IsNullOrEmpty(outfit) || outfit == "Default")
            {
                AstraImage.Source = LoadFrozenImage($"/assets/{state}/{state}.png", UriKind.RelativeOrAbsolute);
            }
            else
            {
                string imagePath = Path.Combine(AssetPathHelper.AssetsRoot, state, "wardrobe", outfit, $"{state}_{outfit}.png");

                if (AssetPathHelper.IsInsideAssets(imagePath) && File.Exists(imagePath))
                {
                    AstraImage.Source = LoadFrozenImage(imagePath, UriKind.Absolute);
                }
                else
                {
                    AstraImage.Source = LoadFrozenImage($"/assets/{state}/{state}.png", UriKind.RelativeOrAbsolute);
                }
            }
        }

        private static BitmapImage? LoadFrozenImage(string uri, UriKind uriKind)
        {
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(uri, uriKind);
                bitmap.DecodePixelWidth = 360;
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
            catch
            {
                return null;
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

        private void BtnCalendar_Click(object sender, RoutedEventArgs e) => SwitchTab(viewCalendar);
        private void BtnNotes_Click(object sender, RoutedEventArgs e) => SwitchTab(viewNotes);
        private void BtnTasks_Click(object sender, RoutedEventArgs e) => SwitchTab(viewTasks);
        private void BtnCanvas_Click(object sender, RoutedEventArgs e) => SwitchTab(viewCanvas);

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
            if (System.Windows.Application.Current.Windows.OfType<PomodoroSetupWindow>().Any()) return;

            if (mainWindow != null)
            {
                mainWindow.OpenExclusiveWindow(new PomodoroSetupWindow(mainWindow));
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
            MemoryOptimizer.TrimSoon();
            base.OnClosed(e);
        }
    }
}
