using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace AstraCosmeris_
{
    public class PaletteItem
    {
        public string Icon { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string ActionCommand { get; set; } = "";
        public string MetaData { get; set; } = ""; // Dùng để lưu đường dẫn file, URL hoặc thông số phụ
        public bool IsDangerous { get; set; } = false;
    }

    public partial class ChatInputWindow : Window
    {
        private MainWindow parentPet;
        private SpeechBubble? thinkingBubble;
        private static List<string> _history = new List<string>();
        private int _historyIndex = -1;
        private List<PaletteItem> _systemCommands = new List<PaletteItem>();
        private bool _isSuggestionsOpen = false;
        private bool _allowAnimatedClose = false;
        private bool _isClosingAnimation = false;

        // --- WIN API CHO SYSTEM CONTROLS ---
        [DllImport("user32.dll")]
        public static extern void LockWorkStation();

        [DllImport("powrprof.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

        [DllImport("user32.dll")]
        static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, int dwExtraInfo);
        const int VK_VOLUME_MUTE = 0xAD;
        const int VK_VOLUME_UP = 0xAF;

        public ChatInputWindow(MainWindow parent)
        {
            InitializeComponent();
            parentPet = parent;
            InitSystemCommands();

            this.Loaded += (s, e) => {
                PlayOpenAnimation();
                InputBox.Focus();
            };
            this.Closing += ChatInputWindow_Closing;
        }

        private void PlayOpenAnimation()
        {
            StopPaletteAnimations();
            UpdateLayout();

            double targetLeft = double.IsNaN(Left) ? GetCenteredScreenLeft() : Left;
            double targetTop = double.IsNaN(Top) ? GetCenteredScreenTop() : Top;
            System.Windows.Point start = GetAstraOrigin();

            Left = start.X;
            Top = start.Y;
            Opacity = 0;
            PaletteScale.ScaleX = 0.72;
            PaletteScale.ScaleY = 0.72;
            PaletteSlide.Y = 14;

            var flyEase = new CubicEase { EasingMode = EasingMode.EaseOut };
            var popEase = new BackEase { Amplitude = 0.24, EasingMode = EasingMode.EaseOut };

            BeginAnimation(Window.LeftProperty, new DoubleAnimation(targetLeft, TimeSpan.FromMilliseconds(360)) { EasingFunction = flyEase });
            BeginAnimation(Window.TopProperty, new DoubleAnimation(targetTop, TimeSpan.FromMilliseconds(420)) { EasingFunction = popEase });
            BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(230)) { BeginTime = TimeSpan.FromMilliseconds(45) });
            PaletteScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(330)) { EasingFunction = popEase });
            PaletteScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(330)) { EasingFunction = popEase });
            PaletteSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(260)) { EasingFunction = flyEase });

            Dispatcher.BeginInvoke(new Action(() => InputBox.Focus()), DispatcherPriority.ApplicationIdle);
        }

        private void ChatInputWindow_Closing(object? sender, CancelEventArgs e)
        {
            if (_allowAnimatedClose || _isClosingAnimation || !IsVisible) return;

            e.Cancel = true;
            PlayCloseAnimation(() =>
            {
                _allowAnimatedClose = true;
                Close();
            });
        }

        private void PlayCloseAnimation(Action completed)
        {
            _isClosingAnimation = true;
            StopPaletteAnimations();

            System.Windows.Point target = GetAstraOrigin();
            var easeIn = new CubicEase { EasingMode = EasingMode.EaseIn };
            DoubleAnimation fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(190))
            {
                BeginTime = TimeSpan.FromMilliseconds(35),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };
            fade.Completed += (s, e) => completed();

            BeginAnimation(Window.LeftProperty, new DoubleAnimation(target.X, TimeSpan.FromMilliseconds(260)) { EasingFunction = easeIn });
            BeginAnimation(Window.TopProperty, new DoubleAnimation(target.Y, TimeSpan.FromMilliseconds(280)) { EasingFunction = easeIn });
            BeginAnimation(OpacityProperty, fade);
            PaletteScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.74, TimeSpan.FromMilliseconds(240)) { EasingFunction = easeIn });
            PaletteScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.74, TimeSpan.FromMilliseconds(240)) { EasingFunction = easeIn });
            PaletteSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, TimeSpan.FromMilliseconds(220)) { EasingFunction = easeIn });
        }

        private void StopPaletteAnimations()
        {
            BeginAnimation(Window.LeftProperty, null);
            BeginAnimation(Window.TopProperty, null);
            BeginAnimation(OpacityProperty, null);
            PaletteScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            PaletteScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            PaletteSlide.BeginAnimation(TranslateTransform.YProperty, null);
        }

        private System.Windows.Point GetAstraOrigin()
        {
            double width = ActualWidth > 0 ? ActualWidth : Width;
            double height = ActualHeight > 0 ? ActualHeight : 120;
            return new System.Windows.Point(
                parentPet.Left + parentPet.Width / 2 - width / 2,
                parentPet.Top + parentPet.Height / 2 - height / 2);
        }

        private double GetCenteredScreenLeft()
        {
            Rect wa = MonitorWorkAreaHelper.GetWorkArea(parentPet);
            double width = ActualWidth > 0 ? ActualWidth : Width;
            return wa.Left + (wa.Width - width) / 2;
        }

        private double GetCenteredScreenTop()
        {
            Rect wa = MonitorWorkAreaHelper.GetWorkArea(parentPet);
            double height = ActualHeight > 0 ? ActualHeight : 120;
            return wa.Top + (wa.Height - height) / 2;
        }

        private void InitSystemCommands()
        {
            _systemCommands = new List<PaletteItem>
            {
                new PaletteItem { Icon = "🔒", Title = "/lock", Description = Ui("Lock the screen immediately", "Khóa màn hình ngay lập tức"), ActionCommand = "sys_lock", IsDangerous = true },
                new PaletteItem { Icon = "🌙", Title = "/sleep", Description = Ui("Put the computer to sleep (confirmation required)", "Đưa máy vào chế độ ngủ (cần xác nhận)"), ActionCommand = "sys_sleep", IsDangerous = true },
                new PaletteItem { Icon = "🔇", Title = "/mute", Description = Ui("Toggle system audio", "Tắt/Bật âm thanh hệ thống"), ActionCommand = "sys_mute" },
                new PaletteItem { Icon = "🛑", Title = "/shutdown", Description = Ui("Shut down the computer (confirmation required)", "Tắt máy tính (cần xác nhận)"), ActionCommand = "sys_shutdown", IsDangerous = true },
                new PaletteItem { Icon = "🔄", Title = "/reboot", Description = Ui("Restart the computer (confirmation required)", "Khởi động lại máy tính (cần xác nhận)"), ActionCommand = "sys_reboot", IsDangerous = true },
                new PaletteItem { Icon = "⏱️", Title = "/timer", Description = Ui("Start a quick Pomodoro timer (example: /timer 15)", "Hẹn giờ Pomodoro nhanh (VD: /timer 15)"), ActionCommand = "sys_timer" },
                new PaletteItem { Icon = "🔍", Title = "/find", Description = Ui("Find a file on this computer", "Tìm kiếm file nhanh trong máy"), ActionCommand = "sys_find" },
                new PaletteItem { Icon = "🌐", Title = "/edge", Description = Ui("Open Microsoft Edge", "Mở Microsoft Edge"), ActionCommand = "edge" },
                new PaletteItem { Icon = "📄", Title = "/word", Description = Ui("Open Microsoft Word", "Mở Microsoft Word"), ActionCommand = "word" },
                new PaletteItem { Icon = "🗓️", Title = "/calendar", Description = Ui("Open Calendar", "Mở Lịch trình"), ActionCommand = "calendar" },
                new PaletteItem { Icon = "⚙️", Title = "/settings", Description = Ui("Open Settings", "Mở Cài đặt"), ActionCommand = "settings" },
                new PaletteItem { Icon = "💬", Title = "/bigchat", Description = Ui("Open Big Chat", "Mở Chat Lịch sử"), ActionCommand = "bigchat" },
                new PaletteItem { Icon = "🎮", Title = "/gamemode creative", Description = Ui("Creative mode (confirmation required)", "Chế độ sáng tạo (cần xác nhận)"), ActionCommand = "sys_creative", IsDangerous = true },
                new PaletteItem { Icon = "👋", Title = "/exit", Description = Ui("Close Astra", "Đóng Astra"), ActionCommand = "exit" },
                new PaletteItem { Icon = "✂️", Title = "/snip", Description = Ui("Open the snipping tool", "Mở công cụ cắt/chụp màn hình"), ActionCommand = "sys_snip" },
                new PaletteItem { Icon = "🧹", Title = "/cleartemp", Description = Ui("Safely clean temporary files (confirmation required)", "Dọn Temp an toàn (cần xác nhận)"), ActionCommand = "sys_cleartemp", IsDangerous = true },
                new PaletteItem { Icon = "💀", Title = Ui("/kill [app name]", "/kill [tên app]"), Description = Ui("Force-close a frozen app (confirmation required)", "Tắt ép phần mềm bị treo (cần xác nhận)"), ActionCommand = "sys_kill", IsDangerous = true },
            };
        }

        private static string Ui(string english, string vietnamese) =>
            DataManager.Data.UiConfig.LanguageCode.Equals("vi", StringComparison.OrdinalIgnoreCase) ? vietnamese : english;

        private async void InputBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            string text = InputBox.Text;
            TxtPlaceholder.Visibility = string.IsNullOrEmpty(text) ? Visibility.Visible : Visibility.Collapsed;

            if (string.IsNullOrWhiteSpace(text))
            {
                HideSuggestions();
                return;
            }

            // 1. TÍNH TOÁN MATH TRỰC TIẾP (Calculator)
            if (Regex.IsMatch(text, @"^[\d\+\-\*\/\(\)\.\s]+$") && text.Any(char.IsDigit) && text.Any(c => "+-*/".Contains(c)))
            {
                try
                {
                    var result = new DataTable().Compute(text, null);
                    ShowQuickList(new List<PaletteItem> { new PaletteItem { Icon = "🧮", Title = result.ToString() ?? "", Description = Ui("Calculation result (press Enter to copy)", "Kết quả phép tính (Enter để chép)"), ActionCommand = "copy_clipboard", MetaData = result.ToString() ?? "" } });
                    return;
                }
                catch { }
            }

            // 2. LỆNH HỆ THỐNG CƠ BẢN (/)
            if (text.StartsWith("/"))
            {
                if (text.Equals("/bankai", StringComparison.OrdinalIgnoreCase))
                {
                    ShowQuickList(new List<PaletteItem> { new PaletteItem { Icon = "✦", Title = "Bankai", Description = Ui("A harmless visual effect that does not touch the system.", "Một hiệu ứng nhỏ, không đụng tới hệ thống."), ActionCommand = "egg_bankai" } });
                    return;
                }

                if (text.StartsWith("/find "))
                {
                    string query = text.Substring(6).Trim();
                    if (query.Length > 2) await LiveSearchFilesAsync(query);
                    return;
                }

                if (text.StartsWith("/timer "))
                {
                    string mins = text.Substring(7).Trim();
                    ShowQuickList(new List<PaletteItem> { new PaletteItem { Icon = "⏱️", Title = Ui($"Start a {mins}-minute timer", $"Bật đồng hồ {mins} phút"), Description = Ui("Press Enter to start the countdown", "Enter để đếm ngược ngay"), ActionCommand = "start_timer", MetaData = mins } });
                    return;
                }

                // THÊM ĐOẠN NÀY
                if (text.StartsWith("/kill "))
                {
                    string appName = text.Substring(6).Trim();
                    ShowQuickList(new List<PaletteItem> { new PaletteItem { Icon = "💀", Title = Ui($"Force-close '{appName}'", $"Tắt ép '{appName}'"), Description = Ui("Force-close this app after confirmation", "Buộc đóng ứng dụng này sau khi xác nhận"), ActionCommand = "sys_kill", MetaData = appName, IsDangerous = true } });
                    return;
                }

                var filtered = _systemCommands.Where(c => c.Title.ToLower().Contains(text.ToLower())).ToList();
                ShowQuickList(filtered);
            }
            // THÊM ĐOẠN NÀY LÀM LỆNH NOTE MỚI
            else if (text.StartsWith("!note "))
            {
                string noteText = text.Substring(6).Trim();
                ShowQuickList(new List<PaletteItem> { new PaletteItem { Icon = "📝", Title = Ui("Pin a floating note to the desktop", "Dán giấy ghi chú ra màn hình"), Description = noteText, ActionCommand = "quick_floating_note", MetaData = noteText } });
            }
            // 3. QUICK ADD (+, @)
            else if (text.StartsWith("+") || text.StartsWith("@"))
            {
                ShowQuickList(new List<PaletteItem>
                {
                    new PaletteItem { Icon = "✅", Title = Ui("+task [details]", "+task [nội dung]"), Description = Ui("Quickly add a task", "Thêm nhanh công việc"), ActionCommand = "quick_task" },
                    new PaletteItem { Icon = "🎉", Title = Ui("+event [event name]", "+event [tên sự kiện]"), Description = Ui("Quickly create an event", "Tạo nhanh sự kiện"), ActionCommand = "quick_event" }
                });
            }
            // 4. WEB SEARCH HOẶC MỞ URL (?, >)
            else if (text.StartsWith("?"))
            {
                string query = text.Substring(1).Trim();
                ShowQuickList(new List<PaletteItem> { new PaletteItem { Icon = "🌍", Title = Ui($"Search Google: {query}", $"Tìm Google: {query}"), Description = Ui("Open the search in your browser", "Mở trình duyệt tìm kiếm"), ActionCommand = "web_search", MetaData = query } });
            }
            else if (text.StartsWith(">"))
            {
                string url = text.Substring(1).Trim();
                ShowQuickList(new List<PaletteItem> { new PaletteItem { Icon = "🔗", Title = Ui($"Open: {url}", $"Truy cập: {url}"), Description = Ui("Open this address", "Mở đường dẫn này"), ActionCommand = "open_url", MetaData = url } });
            }
            else
            {
                HideSuggestions();
            }
        }

        private void ShowQuickList(List<PaletteItem> items)
        {
            if (items.Any())
            {
                LstSuggestions.ItemsSource = items;
                if (!_isSuggestionsOpen)
                {
                    _isSuggestionsOpen = true;
                    SuggestionsContainer.Visibility = Visibility.Visible;

                    // Mờ dần + trượt nảy nhẹ (BackEase)
                    DoubleAnimation fadeIn = new DoubleAnimation { To = 1.0, Duration = TimeSpan.FromMilliseconds(250), EasingFunction = new CircleEase { EasingMode = EasingMode.EaseOut } };
                    DoubleAnimation slideDown = new DoubleAnimation { From = -20, To = 0, Duration = TimeSpan.FromMilliseconds(350), EasingFunction = new BackEase { Amplitude = 0.4, EasingMode = EasingMode.EaseOut } };

                    SuggestionsContainer.BeginAnimation(UIElement.OpacityProperty, fadeIn);
                    SuggestionsTranslate.BeginAnimation(TranslateTransform.YProperty, slideDown);
                }
                LstSuggestions.SelectedIndex = 0;
                ScrollSelectedSuggestionIntoView();
                MoveSuggestionBlobToSelection(true);
            }
            else HideSuggestions();
        }

        private void HideSuggestions()
        {
            if (_isSuggestionsOpen)
            {
                _isSuggestionsOpen = false;

                // Thu lên mượt mà
                DoubleAnimation fadeOut = new DoubleAnimation { To = 0.0, Duration = TimeSpan.FromMilliseconds(150), EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
                DoubleAnimation slideUp = new DoubleAnimation { To = -15, Duration = TimeSpan.FromMilliseconds(150), EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };

                fadeOut.Completed += (s, e) => {
                    if (!_isSuggestionsOpen) SuggestionsContainer.Visibility = Visibility.Collapsed;
                };

                SuggestionsContainer.BeginAnimation(UIElement.OpacityProperty, fadeOut);
                SuggestionsTranslate.BeginAnimation(TranslateTransform.YProperty, slideUp);
                SuggestionBlob.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(120)));
            }
        }

        private static string[] GetSearchRoots()
        {
            return new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")
            };
        }

        private static bool TryNormalizeSearchQuery(string query, out string normalizedQuery)
        {
            normalizedQuery = query.Trim();
            if (normalizedQuery.Length < 3 || normalizedQuery.Length > 80) return false;
            if (normalizedQuery.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return false;
            if (normalizedQuery.Contains('*') || normalizedQuery.Contains('?')) return false;
            return true;
        }

        private async Task LiveSearchFilesAsync(string query)
        {
            if (!TryNormalizeSearchQuery(query, out string safeQuery))
            {
                ShowQuickList(new List<PaletteItem> { new PaletteItem { Icon = "🔍", Title = Ui("Enter at least 3 characters", "Nhập ít nhất 3 ký tự"), Description = Ui("Do not use wildcard characters such as * or ?", "Không dùng ký tự wildcard như * hoặc ?") } });
                return;
            }

            try
            {
                var results = await Task.Run(() =>
                {
                    var found = new List<PaletteItem>();

                    var options = new EnumerationOptions
                    {
                        IgnoreInaccessible = true,
                        RecurseSubdirectories = true
                    };

                    foreach (var path in GetSearchRoots())
                    {
                        if (!Directory.Exists(path)) continue;
                        try
                        {
                            var files = Directory.EnumerateFiles(path, "*", options)
                                .Where(f => Path.GetFileName(f).Contains(safeQuery, StringComparison.OrdinalIgnoreCase))
                                .Take(5);

                            foreach (var f in files)
                            {
                                found.Add(new PaletteItem { Icon = "📄", Title = Path.GetFileName(f), Description = f, ActionCommand = "open_file", MetaData = f });
                            }
                        }
                        catch { }
                    }
                    return found;
                });

                if (results.Any()) ShowQuickList(results);
                else ShowQuickList(new List<PaletteItem> { new PaletteItem { Icon = "❌", Title = Ui("No results", "Không tìm thấy"), Description = Ui("No matching files were found in Desktop, Documents, or Downloads.", "Không có file nào khớp trên Desktop/Doc/Downloads") } });
            }
            catch { }
        }

        private void InputBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (_isSuggestionsOpen && LstSuggestions.Items.Count > 0)
            {
                if (e.Key == Key.Down)
                {
                    e.Handled = true;
                    MoveSuggestionSelection(1);
                    return;
                }

                if (e.Key == Key.Up)
                {
                    e.Handled = true;
                    MoveSuggestionSelection(-1);
                    return;
                }

                if (e.Key == Key.Enter && !Keyboard.IsKeyDown(Key.LeftShift))
                {
                    e.Handled = true;
                    TryExecuteSelectedSuggestion();
                    return;
                }
            }
            else
            {
                if (e.Key == Key.Up && _history.Any()) { e.Handled = true; if (_historyIndex == -1) _historyIndex = _history.Count - 1; else if (_historyIndex > 0) _historyIndex--; InputBox.Text = _history[_historyIndex]; InputBox.CaretIndex = InputBox.Text.Length; return; }
                if (e.Key == Key.Down && _history.Any()) { e.Handled = true; if (_historyIndex >= 0 && _historyIndex < _history.Count - 1) { _historyIndex++; InputBox.Text = _history[_historyIndex]; } else { _historyIndex = -1; InputBox.Text = ""; } InputBox.CaretIndex = InputBox.Text.Length; return; }
            }

            if (e.Key == Key.Enter && !Keyboard.IsKeyDown(Key.LeftShift))
            {
                e.Handled = true;
                ExecuteCurrentInput();
            }
        }

        private void MoveSuggestionSelection(int delta)
        {
            if (LstSuggestions.Items.Count == 0) return;

            int currentIndex = LstSuggestions.SelectedIndex < 0 ? 0 : LstSuggestions.SelectedIndex;
            LstSuggestions.SelectedIndex = Math.Clamp(currentIndex + delta, 0, LstSuggestions.Items.Count - 1);
            ScrollSelectedSuggestionIntoView();
        }

        private void ScrollSelectedSuggestionIntoView()
        {
            if (!_isSuggestionsOpen || LstSuggestions.SelectedItem == null) return;

            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_isSuggestionsOpen && LstSuggestions.SelectedItem != null)
                {
                    LstSuggestions.ScrollIntoView(LstSuggestions.SelectedItem);
                    MoveSuggestionBlobToSelection();
                }
            }), DispatcherPriority.Background);
        }

        private void MoveSuggestionBlobToSelection(bool instant = false)
        {
            if (!_isSuggestionsOpen || LstSuggestions.SelectedItem == null) return;

            if (LstSuggestions.ItemContainerGenerator.ContainerFromItem(LstSuggestions.SelectedItem) is not ListBoxItem item)
            {
                Dispatcher.BeginInvoke(new Action(() => MoveSuggestionBlobToSelection(instant)), DispatcherPriority.Loaded);
                return;
            }

            MoveSuggestionBlobToItem(item, instant);
        }

        private void MoveSuggestionBlobToItem(ListBoxItem item, bool instant = false)
        {
            if (SuggestionBlobTranslate == null || SuggestionsHost == null) return;

            SuggestionsHost.UpdateLayout();
            double targetY;
            try
            {
                targetY = item.TranslatePoint(new System.Windows.Point(0, 0), SuggestionsHost).Y;
            }
            catch (InvalidOperationException)
            {
                return;
            }

            if (targetY < -item.ActualHeight || targetY > SuggestionsHost.ActualHeight)
                return;

            double height = Math.Max(42, item.ActualHeight);
            double distance = Math.Abs(targetY - SuggestionBlobTranslate.Y);
            int durationMs = instant ? 1 : (distance > height * 1.6 ? 135 : 185);

            SuggestionBlob.Height = height;
            SuggestionBlob.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.96, TimeSpan.FromMilliseconds(instant ? 1 : 90))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            });
            SuggestionBlobTranslate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(targetY, TimeSpan.FromMilliseconds(durationMs))
            {
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseOut }
            });
        }

        private void InputBox_SelectionChanged(object sender, RoutedEventArgs e)
        {
            if (!InputBox.IsLoaded) return;

            try
            {
                // Lấy tọa độ pixel của con trỏ hiện tại
                // Xóa phần , logicalDirection: LogicalDirection.Forward đi nhé
                var rect = InputBox.GetRectFromCharacterIndex(InputBox.CaretIndex);

                // Nếu đang ở đầu dòng hoặc chưa có chữ, rect có thể bị Empty, ta set tọa độ tay cho nó
                if (rect.IsEmpty)
                {
                    rect = new Rect(2, 4, 0, 0); // Tọa độ mặc định khi ô nhập trống
                }

                // 1. TẠO ANIMATION LƯỚT ĐI MƯỢT MÀ
                DoubleAnimation moveX = new DoubleAnimation
                {
                    To = rect.Left,
                    Duration = TimeSpan.FromMilliseconds(90), // Tốc độ lướt (ms)
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                DoubleAnimation moveY = new DoubleAnimation
                {
                    To = rect.Top,
                    Duration = TimeSpan.FromMilliseconds(90),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };

                CaretTranslate.BeginAnimation(TranslateTransform.XProperty, moveX);
                CaretTranslate.BeginAnimation(TranslateTransform.YProperty, moveY);

                // 2. TẠO ANIMATION NHẤP NHÁY
                SmoothCaret.BeginAnimation(UIElement.OpacityProperty, null); // Dừng nhấp nháy khi đang gõ
                SmoothCaret.Opacity = 1;

                DoubleAnimation blink = new DoubleAnimation
                {
                    From = 1,
                    To = 0,
                    Duration = TimeSpan.FromMilliseconds(500),
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    BeginTime = TimeSpan.FromMilliseconds(600) // Ngưng gõ 600ms mới bắt đầu nháy
                };
                SmoothCaret.BeginAnimation(UIElement.OpacityProperty, blink);
            }
            catch { }
        }

        private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Escape) this.Close(); }
        private void LstSuggestions_SelectionChanged(object sender, SelectionChangedEventArgs e) => ScrollSelectedSuggestionIntoView();
        private void LstSuggestions_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => TryExecuteSelectedSuggestion();

        private void LstSuggestions_PreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject) is not ListBoxItem item)
                return;

            if (!Equals(LstSuggestions.SelectedItem, item.DataContext))
                LstSuggestions.SelectedItem = item.DataContext;
            else
                MoveSuggestionBlobToItem(item);
        }

        private void LstSuggestions_PreviewMouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject) is not ListBoxItem item)
                return;

            LstSuggestions.SelectedItem = item.DataContext;
            e.Handled = true;
            TryExecuteSelectedSuggestion();
        }

        private static T? FindAncestor<T>(DependencyObject? source) where T : DependencyObject
        {
            while (source != null)
            {
                if (source is T typed) return typed;
                source = VisualTreeHelper.GetParent(source);
            }

            return null;
        }

        private void ExecuteCurrentInput()
        {
            if (TryExecuteSelectedSuggestion())
                return;

            string rawText = InputBox.Text.Trim();
            if (string.IsNullOrEmpty(rawText)) return;

            TutorialManager.CompleteQuest("chat", parentPet);

            if (!_history.Contains(rawText)) _history.Add(rawText);
            _historyIndex = -1;
            InputBox.Text = "";

            if (rawText.StartsWith("+task") || rawText.StartsWith("@task"))
            {
                string content = rawText.Substring(rawText.IndexOf("task") + 4).Trim();
                if (!string.IsNullOrEmpty(content))
                {
                    string todayKey = DateTime.Now.ToString("yyyy-MM-dd");
                    if (DataManager.Data.Tasks.TryGetValue(todayKey, out string? existingTasks)) DataManager.Data.Tasks[todayKey] = existingTasks + Environment.NewLine + content;
                    else DataManager.Data.Tasks[todayKey] = content;
                    DataManager.SaveData();
                    ShowActionBubble(Ui("✅ Task added!", "✅ Thêm nhanh Task thành công!"));
                }
                this.Close(); return;
            }

            if (rawText.StartsWith("+event") || rawText.StartsWith("@event"))
            {
                string title = rawText.Substring(rawText.IndexOf("event") + 5).Trim();
                if (!string.IsNullOrEmpty(title))
                {
                    DataManager.Data.Events.Add(new AstraEvent { Title = title, Date = DateTime.Now, Type = Ui("Other", "Khác"), Location = "", Repeat = Ui("No repeat", "Không lặp") });
                    DataManager.SaveData();
                    ShowActionBubble(Ui($"🎉 Event scheduled: {title}", $"🎉 Đã lên lịch: {title}"));
                }
                this.Close(); return;
            }

            if (AstraLocalAgent.TryHandleImmediateLocalMessage(parentPet, rawText, out string immediateReply))
            {
                ShowActionBubble(immediateReply);
                this.Close();
                return;
            }

            if (!AstraBrain.CanUseCloudBrain() && AstraLocalAgent.TryHandleLocalMessage(parentPet, rawText, out string localReply))
            {
                ShowActionBubble(localReply);
                this.Close();
                return;
            }

            ProcessAIChat(rawText);
        }

        private bool TryExecuteSelectedSuggestion()
        {
            if (!_isSuggestionsOpen || LstSuggestions.SelectedItem is not PaletteItem selectedItem)
                return false;

            string cmd = selectedItem.ActionCommand;
            if (string.IsNullOrWhiteSpace(cmd))
                return true;

            if (cmd == "quick_task" || cmd == "quick_event")
            {
                if (InputBox.Text.Trim().Length <= 6)
                {
                    InsertSuggestionPrefix(selectedItem);
                    return true;
                }

                HideSuggestions();
                ExecuteCurrentInput();
                return true;
            }
            else if (cmd == "sys_find" || cmd == "sys_timer")
            {
                InsertSuggestionPrefix(selectedItem);
                return true;
            }

            HandleSystemAction(cmd, selectedItem.MetaData);
            this.Close();
            return true;
        }

        private void InsertSuggestionPrefix(PaletteItem selectedItem)
        {
            InputBox.Text = selectedItem.Title.Split('[')[0].Trim() + " ";
            InputBox.CaretIndex = InputBox.Text.Length;
            InputBox.Focus();
        }

        private void HandleSystemAction(string action, string metaData)
        {
            switch (action)
            {
                case "sys_lock":
                    if (ConfirmAction(Ui("Lock the screen?", "Khóa màn hình?"), Ui("Astra will lock Windows now.", "Astra sẽ khóa màn hình Windows ngay bây giờ.")))
                        LockWorkStation();
                    break;

                case "sys_sleep":
                    if (ConfirmAction(Ui("Put the computer to sleep?", "Đưa máy vào Sleep?"), Ui("Running work may be paused.", "Các tác vụ đang chạy có thể bị tạm dừng.")))
                        SetSuspendState(false, true, true);
                    break;

                case "sys_mute":
                    keybd_event(VK_VOLUME_MUTE, 0, 0, 0);
                    ShowActionBubble(Ui("🔇 System audio toggled!", "🔇 Đã chỉnh âm thanh!"));
                    break;

                case "sys_shutdown":
                    if (ConfirmAction(Ui("Shut down the computer?", "Tắt máy tính?"), Ui("Windows will shut down immediately after you confirm.", "Windows sẽ tắt ngay sau khi cậu xác nhận.")))
                        StartSystemProcess("shutdown", "/s", "/t", "0");
                    break;

                case "sys_reboot":
                    if (ConfirmAction(Ui("Restart the computer?", "Khởi động lại máy?"), Ui("Windows will restart immediately after you confirm.", "Windows sẽ reboot ngay sau khi cậu xác nhận.")))
                        StartSystemProcess("shutdown", "/r", "/t", "0");
                    break;

                case "sys_creative":
                    if (!ConfirmAction(Ui("Enable creative mode?", "Bật chế độ sáng tạo?"), Ui("Astra will increase the volume and play a sound effect.", "Astra sẽ tăng âm lượng và phát hiệu ứng âm thanh.")))
                        break;

                    for (int i = 0; i < 50; i++) keybd_event(VK_VOLUME_UP, 0, 0, 0);

                    Task.Run(() => {
                        System.Windows.Application.Current.Dispatcher.Invoke(() => {
                            string audioPath = AssetPathHelper.GetAssetPath("creative.mp3");
                            if (!File.Exists(audioPath)) return;

                            var player = new System.Windows.Media.MediaPlayer();
                            player.Open(new Uri(audioPath, UriKind.Absolute));
                            player.MediaEnded += (s, e) => player.Close();
                            player.Play();
                        });
                    });
                    ShowActionBubble(Ui("👼 CREATIVE MODE: ON!", "👼 CHẾ ĐỘ SÁNG TẠO: BẬT!"));
                    break;

                case "start_timer":
                    if (int.TryParse(metaData, out int mins) && mins >= 1 && mins <= 240)
                    {
                        ShowActionBubble(AstraLocalAgent.ScheduleTimerFromCommand(parentPet, mins));
                    }
                    else
                    {
                        ShowActionBubble(Ui("⏱️ Timer accepts 1 to 240 minutes.", "⏱️ Timer chỉ nhận từ 1 đến 240 phút."));
                    }
                    break;

                case "open_file":
                    OpenLocalSearchResult(metaData);
                    break;

                case "copy_clipboard":
                    System.Windows.Clipboard.SetText(metaData);
                    ShowActionBubble(Ui("📋 Result copied!", "📋 Đã copy kết quả!"));
                    break;

                case "web_search":
                    TryStartShell($"https://www.google.com/search?q={Uri.EscapeDataString(metaData)}");
                    break;

                case "open_url":
                    OpenValidatedUrl(metaData);
                    break;

                case "edge":
                    TryStartShell("msedge");
                    break;

                case "word":
                    TryStartShell("winword");
                    break;

                case "calendar":
                    parentPet.OpenDashboard();
                    break;

                case "settings":
                    parentPet.OpenSettingsWindow();
                    break;

                case "bigchat":
                    if (!parentPet.isBigChatOpen)
                    {
                        parentPet.isBigChatOpen = true;
                        parentPet.bigChatWindow = new ChatHistoryWindow(parentPet);
                        parentPet.bigChatWindow.Closed += (s, args) => { parentPet.isBigChatOpen = false; parentPet.bigChatWindow = null; parentPet.ChangeState(PetState.Idle); };
                        parentPet.OpenExclusiveWindow(parentPet.bigChatWindow);
                    }
                    break;

                case "exit":
                    Task.Delay(500).ContinueWith(_ => System.Windows.Application.Current.Dispatcher.Invoke(() => parentPet.Close()));
                    break;

                case "sys_snip":
                    TryStartShell("ms-screenclip:");
                    ShowActionBubble(Ui("📸 Snipping tool opened!", "📸 Chụp ảnh nào!"));
                    break;

                case "sys_cleartemp":
                    if (!ConfirmAction(Ui("Clean the Temp folder?", "Dọn thư mục Temp?"), Ui("Astra will delete temporary files that can safely be removed from the Windows Temp folder.", "Astra sẽ xóa các file tạm có thể xóa được trong thư mục Temp của Windows.")))
                        break;

                    int deletedCount = ClearTempFiles();
                    ShowActionBubble(Ui($"🧹 Cleaned {deletedCount} temporary items.", $"🧹 Đã dọn {deletedCount} mục tạm."));
                    break;

                case "sys_kill":
                    if (!TryNormalizeProcessName(metaData, out string processName))
                    {
                        ShowActionBubble(Ui("The application name is invalid.", "Tên ứng dụng không hợp lệ."));
                        break;
                    }

                    if (ConfirmAction(Ui("Force-close the application?", "Tắt ép ứng dụng?"), Ui($"Astra will run taskkill for {processName}.", $"Astra sẽ chạy taskkill cho {processName}.")))
                    {
                        StartSystemProcess("taskkill", "/f", "/im", processName);
                        ShowActionBubble(Ui($"Sent the close command for {processName}.", $"Đã gửi lệnh tắt {processName}."));
                    }
                    break;

                case "egg_bankai":
                    PlayBankaiEasterEgg();
                    break;

                case "quick_floating_note":
                    var newNote = new AstraNote
                    {
                        Content = metaData,
                        IsFloating = true,
                        Left = parentPet.Left + 50,
                        Top = parentPet.Top + 50,
                        OrderIndex = DateTime.Now.Ticks
                    };
                    NoteManager.AllNotes.Add(newNote);
                    NoteManager.SaveNotes();
                    new FloatingNoteWindow(newNote).Show();
                    ShowActionBubble(Ui("📝 Floating note pinned!", "📝 Đã dán bùa chú!"));
                    break;
            }
        }

        private void PlayBankaiEasterEgg()
        {
            parentPet.ChangeState(PetState.Happy);
            var spin = new DoubleAnimation(parentPet.DragRotation.Angle + 720, TimeSpan.FromMilliseconds(850))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            };
            parentPet.DragRotation.BeginAnimation(RotateTransform.AngleProperty, spin);
            SpeechBubble.ShowAttached("Bankai. Productivity pressure: released.", parentPet, 3500);
        }

        private bool ConfirmAction(string title, string message)
        {
            return AstraDialogWindow.Confirm(title, message, Ui("Continue", "Làm nhé"), Ui("Cancel", "Thôi"));
        }

        private static void StartSystemProcess(string fileName, params string[] arguments)
        {
            var startInfo = new ProcessStartInfo(fileName)
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };

            foreach (string argument in arguments)
                startInfo.ArgumentList.Add(argument);

            Process.Start(startInfo);
        }

        private void TryStartShell(string target)
        {
            try
            {
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            }
            catch
            {
                ShowActionBubble(Ui("Astra could not open that command.", "Không mở được lệnh này."));
            }
        }

        private void OpenValidatedUrl(string input)
        {
            string candidate = input.Trim();
            if (!candidate.Contains("://", StringComparison.Ordinal))
                candidate = "https://" + candidate;

            if (!Uri.TryCreate(candidate, UriKind.Absolute, out Uri? uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                ShowActionBubble(Ui("That address is invalid.", "Đường dẫn không hợp lệ."));
                return;
            }

            TryStartShell(uri.AbsoluteUri);
        }

        private void OpenLocalSearchResult(string path)
        {
            try
            {
                string fullPath = Path.GetFullPath(path);
                if (!File.Exists(fullPath) && !Directory.Exists(fullPath))
                {
                    ShowActionBubble(Ui("That file no longer exists.", "File không còn tồn tại."));
                    return;
                }

                if (!IsInsideSearchRoot(fullPath))
                {
                    ShowActionBubble(Ui("Astra only opens files from Desktop, Documents, or Downloads.", "Astra chỉ mở file từ Desktop, Documents hoặc Downloads."));
                    return;
                }

                TryStartShell(fullPath);
            }
            catch
            {
                ShowActionBubble(Ui("Astra could not open that file.", "Không mở được file này."));
            }
        }

        private static bool IsInsideSearchRoot(string path)
        {
            string fullPath = Path.GetFullPath(path);

            foreach (string root in GetSearchRoots().Where(Directory.Exists))
            {
                string fullRoot = EnsureTrailingSeparator(Path.GetFullPath(root));
                if (fullPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static bool TryNormalizeProcessName(string input, out string processName)
        {
            processName = "";
            string trimmed = input.Trim();
            if (string.IsNullOrWhiteSpace(trimmed)) return false;
            if (trimmed.Contains('*') || trimmed.Contains('?')) return false;
            if (!string.Equals(trimmed, Path.GetFileName(trimmed), StringComparison.Ordinal)) return false;

            if (!trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                trimmed += ".exe";

            if (!Regex.IsMatch(trimmed, @"^[A-Za-z0-9_. -]{1,64}\.exe$", RegexOptions.IgnoreCase))
                return false;

            processName = trimmed;
            return true;
        }

        private static int ClearTempFiles()
        {
            int deleted = 0;
            string tempRoot = EnsureTrailingSeparator(Path.GetFullPath(Path.GetTempPath()));

            foreach (string entry in Directory.EnumerateFileSystemEntries(tempRoot))
            {
                try
                {
                    string fullPath = Path.GetFullPath(entry);
                    if (!fullPath.StartsWith(tempRoot, StringComparison.OrdinalIgnoreCase)) continue;

                    FileAttributes attributes = File.GetAttributes(fullPath);
                    if ((attributes & FileAttributes.ReparsePoint) != 0) continue;

                    if ((attributes & FileAttributes.Directory) != 0)
                        Directory.Delete(fullPath, recursive: true);
                    else
                        File.Delete(fullPath);

                    deleted++;
                }
                catch { }
            }

            return deleted;
        }

        private static string EnsureTrailingSeparator(string path)
        {
            return path.EndsWith(Path.DirectorySeparatorChar) ? path : path + Path.DirectorySeparatorChar;
        }

        private async void ProcessAIChat(string userText)
        {
            DataManager.AddChatMessage("user", userText, "bubble");

            parentPet.ChangeState(PetState.Thinking);
            thinkingBubble = SpeechBubble.ShowAttached(
                Ui("💭 Hmm... let me think for a moment.", "💭 Hmm... để tớ nghĩ xíu~"),
                parentPet,
                99999,
                SpeechBubbleKind.Thinking);
            this.Hide();

            string reply = await AstraBrain.ThinkAndReply();
            if (AstraLocalAgent.TryExecuteToolProtocolReply(parentPet, reply, out string toolReply))
                reply = toolReply;

            DataManager.AddChatMessage("assistant", reply, "cloud");

            thinkingBubble?.CloseBubble(keepState: true);
            parentPet.ChangeState(PetState.Happy);
            SpeechBubble.ShowAttached(reply, parentPet, 10000);
            this.Close();
        }

        private void ShowActionBubble(string text)
        {
            parentPet.ChangeState(PetState.Happy);
            SpeechBubble.ShowAttached(text, parentPet, 3000);
        }

        protected override void OnClosed(EventArgs e)
        {
            SmoothCaret.BeginAnimation(UIElement.OpacityProperty, null);
            StopPaletteAnimations();
            MemoryOptimizer.TrimSoon();
            base.OnClosed(e);
        }
    }
}
