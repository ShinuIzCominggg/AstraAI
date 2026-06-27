using System;
using System.Collections.Generic;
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
                InputBox.Focus();
            };
        }

        private void InitSystemCommands()
        {
            _systemCommands = new List<PaletteItem>
            {
                new PaletteItem { Icon = "🔒", Title = "/lock", Description = "Khóa màn hình ngay lập tức", ActionCommand = "sys_lock", IsDangerous = true },
                new PaletteItem { Icon = "🌙", Title = "/sleep", Description = "Đưa máy vào chế độ ngủ (cần xác nhận)", ActionCommand = "sys_sleep", IsDangerous = true },
                new PaletteItem { Icon = "🔇", Title = "/mute", Description = "Tắt/Bật âm thanh hệ thống", ActionCommand = "sys_mute" },
                new PaletteItem { Icon = "🛑", Title = "/shutdown", Description = "Tắt máy tính (cần xác nhận)", ActionCommand = "sys_shutdown", IsDangerous = true },
                new PaletteItem { Icon = "🔄", Title = "/reboot", Description = "Khởi động lại máy tính (cần xác nhận)", ActionCommand = "sys_reboot", IsDangerous = true },
                new PaletteItem { Icon = "⏱️", Title = "/timer", Description = "Hẹn giờ Pomodoro nhanh (VD: /timer 15)", ActionCommand = "sys_timer" },
                new PaletteItem { Icon = "🔍", Title = "/find", Description = "Tìm kiếm file nhanh trong máy", ActionCommand = "sys_find" },
                new PaletteItem { Icon = "🌐", Title = "/edge", Description = "Mở Microsoft Edge", ActionCommand = "edge" },
                new PaletteItem { Icon = "📄", Title = "/word", Description = "Mở Microsoft Word", ActionCommand = "word" },
                new PaletteItem { Icon = "🗓️", Title = "/calendar", Description = "Mở Lịch trình", ActionCommand = "calendar" },
                new PaletteItem { Icon = "⚙️", Title = "/settings", Description = "Mở Cài đặt", ActionCommand = "settings" },
                new PaletteItem { Icon = "💬", Title = "/bigchat", Description = "Mở Chat Lịch sử", ActionCommand = "bigchat" },
                new PaletteItem { Icon = "🎮", Title = "/gamemode creative", Description = "Chế độ sáng tạo (cần xác nhận)", ActionCommand = "sys_creative", IsDangerous = true }, // EASTER EGG!
                new PaletteItem { Icon = "👋", Title = "/exit", Description = "Đóng Astra", ActionCommand = "exit" },
                new PaletteItem { Icon = "✂️", Title = "/snip", Description = "Mở công cụ cắt/chụp màn hình", ActionCommand = "sys_snip" },
                new PaletteItem { Icon = "🧹", Title = "/cleartemp", Description = "Dọn Temp an toàn (cần xác nhận)", ActionCommand = "sys_cleartemp", IsDangerous = true },
                new PaletteItem { Icon = "💀", Title = "/kill [tên app]", Description = "Tắt ép phần mềm bị treo (cần xác nhận)", ActionCommand = "sys_kill", IsDangerous = true },
            };
        }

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
                    ShowQuickList(new List<PaletteItem> { new PaletteItem { Icon = "🧮", Title = result.ToString() ?? "", Description = "Kết quả phép tính (Enter để chép)", ActionCommand = "copy_clipboard", MetaData = result.ToString() ?? "" } });
                    return;
                }
                catch { }
            }

            // 2. LỆNH HỆ THỐNG CƠ BẢN (/)
            if (text.StartsWith("/"))
            {
                if (text.StartsWith("/find "))
                {
                    string query = text.Substring(6).Trim();
                    if (query.Length > 2) await LiveSearchFilesAsync(query);
                    return;
                }

                if (text.StartsWith("/timer "))
                {
                    string mins = text.Substring(7).Trim();
                    ShowQuickList(new List<PaletteItem> { new PaletteItem { Icon = "⏱️", Title = $"Bật đồng hồ {mins} phút", Description = "Enter để đếm ngược ngay", ActionCommand = "start_timer", MetaData = mins } });
                    return;
                }

                // THÊM ĐOẠN NÀY
                if (text.StartsWith("/kill "))
                {
                    string appName = text.Substring(6).Trim();
                    ShowQuickList(new List<PaletteItem> { new PaletteItem { Icon = "💀", Title = $"Tắt ép '{appName}'", Description = "Buộc đóng ứng dụng này sau khi xác nhận", ActionCommand = "sys_kill", MetaData = appName, IsDangerous = true } });
                    return;
                }

                var filtered = _systemCommands.Where(c => c.Title.ToLower().Contains(text.ToLower())).ToList();
                ShowQuickList(filtered);
            }
            // THÊM ĐOẠN NÀY LÀM LỆNH NOTE MỚI
            else if (text.StartsWith("!note "))
            {
                string noteText = text.Substring(6).Trim();
                ShowQuickList(new List<PaletteItem> { new PaletteItem { Icon = "📝", Title = "Dán giấy ghi chú ra màn hình", Description = noteText, ActionCommand = "quick_floating_note", MetaData = noteText } });
            }
            // 3. QUICK ADD (+, @)
            else if (text.StartsWith("+") || text.StartsWith("@"))
            {
                ShowQuickList(new List<PaletteItem>
                {
                    new PaletteItem { Icon = "✅", Title = "+task [nội dung]", Description = "Thêm nhanh công việc", ActionCommand = "quick_task" },
                    new PaletteItem { Icon = "🎉", Title = "+event [tên sự kiện]", Description = "Tạo nhanh sự kiện", ActionCommand = "quick_event" }
                });
            }
            // 4. WEB SEARCH HOẶC MỞ URL (?, >)
            else if (text.StartsWith("?"))
            {
                string query = text.Substring(1).Trim();
                ShowQuickList(new List<PaletteItem> { new PaletteItem { Icon = "🌍", Title = $"Tìm Google: {query}", Description = "Mở trình duyệt tìm kiếm", ActionCommand = "web_search", MetaData = query } });
            }
            else if (text.StartsWith(">"))
            {
                string url = text.Substring(1).Trim();
                ShowQuickList(new List<PaletteItem> { new PaletteItem { Icon = "🔗", Title = $"Truy cập: {url}", Description = "Mở đường dẫn này", ActionCommand = "open_url", MetaData = url } });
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
                if (LstSuggestions.SelectedIndex == -1) LstSuggestions.SelectedIndex = 0;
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
                ShowQuickList(new List<PaletteItem> { new PaletteItem { Icon = "🔍", Title = "Nhập ít nhất 3 ký tự", Description = "Không dùng ký tự wildcard như * hoặc ?" } });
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
                else ShowQuickList(new List<PaletteItem> { new PaletteItem { Icon = "❌", Title = "Không tìm thấy", Description = "Không có file nào khớp trên Desktop/Doc/Downloads" } });
            }
            catch { }
        }

        private void InputBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (LstSuggestions.Visibility == Visibility.Visible)
            {
                if (e.Key == Key.Down) { e.Handled = true; if (LstSuggestions.SelectedIndex < LstSuggestions.Items.Count - 1) LstSuggestions.SelectedIndex++; return; }
                if (e.Key == Key.Up) { e.Handled = true; if (LstSuggestions.SelectedIndex > 0) LstSuggestions.SelectedIndex--; return; }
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
        private void LstSuggestions_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e) => ExecuteCurrentInput();

        private void ExecuteCurrentInput()
        {
            if (LstSuggestions.Visibility == Visibility.Visible && LstSuggestions.SelectedItem is PaletteItem selectedItem)
            {
                string cmd = selectedItem.ActionCommand;
                if (cmd == "quick_task" || cmd == "quick_event")
                {
                    if (InputBox.Text.Trim().Length <= 6)
                    {
                        InputBox.Text = selectedItem.Title.Split('[')[0].Trim() + " ";
                        InputBox.CaretIndex = InputBox.Text.Length;
                        return;
                    }
                }
                else if (cmd == "sys_find" || cmd == "sys_timer")
                {
                    InputBox.Text = selectedItem.Title.Split('[')[0].Trim() + " ";
                    InputBox.CaretIndex = InputBox.Text.Length;
                    return;
                }
                else
                {
                    HandleSystemAction(cmd, selectedItem.MetaData);
                    this.Close();
                    return;
                }
            }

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
                    ShowActionBubble($"✅ Thêm nhanh Task thành công!");
                }
                this.Close(); return;
            }

            if (rawText.StartsWith("+event") || rawText.StartsWith("@event"))
            {
                string title = rawText.Substring(rawText.IndexOf("event") + 5).Trim();
                if (!string.IsNullOrEmpty(title))
                {
                    DataManager.Data.Events.Add(new AstraEvent { Title = title, Date = DateTime.Now, Type = "Khác", Location = "", Repeat = "Không lặp" });
                    DataManager.SaveData();
                    ShowActionBubble($"🎉 Đã lên lịch: {title}");
                }
                this.Close(); return;
            }

            ProcessAIChat(rawText);
        }

        private void HandleSystemAction(string action, string metaData)
        {
            switch (action)
            {
                case "sys_lock":
                    if (ConfirmAction("Khóa màn hình?", "Astra sẽ khóa màn hình Windows ngay bây giờ."))
                        LockWorkStation();
                    break;

                case "sys_sleep":
                    if (ConfirmAction("Đưa máy vào Sleep?", "Các tác vụ đang chạy có thể bị tạm dừng."))
                        SetSuspendState(false, true, true);
                    break;

                case "sys_mute":
                    keybd_event(VK_VOLUME_MUTE, 0, 0, 0);
                    ShowActionBubble("🔇 Đã chỉnh âm thanh!");
                    break;

                case "sys_shutdown":
                    if (ConfirmAction("Tắt máy tính?", "Windows sẽ tắt ngay sau khi cậu xác nhận."))
                        StartSystemProcess("shutdown", "/s", "/t", "0");
                    break;

                case "sys_reboot":
                    if (ConfirmAction("Khởi động lại máy?", "Windows sẽ reboot ngay sau khi cậu xác nhận."))
                        StartSystemProcess("shutdown", "/r", "/t", "0");
                    break;

                case "sys_creative":
                    if (!ConfirmAction("Bật chế độ sáng tạo?", "Astra sẽ tăng âm lượng và phát hiệu ứng âm thanh."))
                        break;

                    for (int i = 0; i < 50; i++) keybd_event(VK_VOLUME_UP, 0, 0, 0);

                    Task.Run(() => {
                        System.Windows.Application.Current.Dispatcher.Invoke(() => {
                            string audioPath = Path.Combine(AppContext.BaseDirectory, "assets", "creative.mp3");
                            if (!File.Exists(audioPath)) return;

                            var player = new System.Windows.Media.MediaPlayer();
                            player.Open(new Uri(audioPath, UriKind.Absolute));
                            player.MediaEnded += (s, e) => player.Close();
                            player.Play();
                        });
                    });
                    ShowActionBubble("👼 CHẾ ĐỘ SÁNG TẠO: BẬT!");
                    break;

                case "start_timer":
                    if (int.TryParse(metaData, out int mins) && mins >= 1 && mins <= 240)
                    {
                        new TomatoTimerWindow(mins, 0, null, parentPet).Show();
                        ShowActionBubble($"⏱️ Đã đặt {mins} phút!");
                    }
                    else
                    {
                        ShowActionBubble("⏱️ Timer chỉ nhận từ 1 đến 240 phút.");
                    }
                    break;

                case "open_file":
                    OpenLocalSearchResult(metaData);
                    break;

                case "copy_clipboard":
                    System.Windows.Clipboard.SetText(metaData);
                    ShowActionBubble("📋 Đã copy kết quả!");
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
                    parentPet.OpenExclusiveWindow(new SettingsWindow());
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
                    ShowActionBubble("📸 Chụp ảnh nào!");
                    break;

                case "sys_cleartemp":
                    if (!ConfirmAction("Dọn thư mục Temp?", "Astra sẽ xóa các file tạm có thể xóa được trong thư mục Temp của Windows."))
                        break;

                    int deletedCount = ClearTempFiles();
                    ShowActionBubble($"🧹 Đã dọn {deletedCount} mục tạm.");
                    break;

                case "sys_kill":
                    if (!TryNormalizeProcessName(metaData, out string processName))
                    {
                        ShowActionBubble("Tên ứng dụng không hợp lệ.");
                        break;
                    }

                    if (ConfirmAction("Tắt ép ứng dụng?", $"Astra sẽ chạy taskkill cho {processName}."))
                    {
                        StartSystemProcess("taskkill", "/f", "/im", processName);
                        ShowActionBubble($"Đã gửi lệnh tắt {processName}.");
                    }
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
                    ShowActionBubble("📝 Đã dán bùa chú!");
                    break;
            }
        }

        private bool ConfirmAction(string title, string message)
        {
            return System.Windows.MessageBox.Show(this, message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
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
                ShowActionBubble("Không mở được lệnh này.");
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
                ShowActionBubble("Đường dẫn không hợp lệ.");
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
                    ShowActionBubble("File không còn tồn tại.");
                    return;
                }

                if (!IsInsideSearchRoot(fullPath))
                {
                    ShowActionBubble("Astra chỉ mở file từ Desktop, Documents hoặc Downloads.");
                    return;
                }

                TryStartShell(fullPath);
            }
            catch
            {
                ShowActionBubble("Không mở được file này.");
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
            string lowerMsg = userText.ToLower();
            if (lowerMsg.Contains("tên tớ là") || lowerMsg.Contains("my name is")) DataManager.AddFact("Tên", userText.Substring(lowerMsg.IndexOf("là") + 2).Trim());

            DataManager.Data.History.Add(new Dictionary<string, string> { { "role", "user" }, { "content", userText } });
            DataManager.SaveData();

            parentPet.ChangeState(PetState.Thinking);
            thinkingBubble = new SpeechBubble("💭 Hmm... để tớ nghĩ xíu~", parentPet, 99999);
            thinkingBubble.Show();
            this.Hide();

            string reply = await AstraBrain.ThinkAndReply();

            DataManager.Data.History.Add(new Dictionary<string, string> { { "role", "assistant" }, { "content", reply } });
            DataManager.SaveData();

            thinkingBubble.CloseBubble(keepState: true);
            parentPet.ChangeState(PetState.Happy);
            new SpeechBubble(reply, parentPet, 10000).Show();
            this.Close();
        }

        private void ShowActionBubble(string text)
        {
            parentPet.ChangeState(PetState.Happy);
            new SpeechBubble(text, parentPet, 3000).Show();
        }
    }
}
