using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using WpfButton = System.Windows.Controls.Button;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfClipboard = System.Windows.Clipboard;
using WpfColor = System.Windows.Media.Color;
using WpfContextMenu = System.Windows.Controls.ContextMenu;
using WpfCursors = System.Windows.Input.Cursors;
using WpfHorizontalAlignment = System.Windows.HorizontalAlignment;
using WpfMenuItem = System.Windows.Controls.MenuItem;
using WpfOpenFileDialog = Microsoft.Win32.OpenFileDialog;
using WpfOrientation = System.Windows.Controls.Orientation;
using WpfTextBox = System.Windows.Controls.TextBox;

namespace AstraCosmeris_
{
    public partial class ChatHistoryWindow : Window
    {
        private readonly MainWindow parentPet;
        private readonly DispatcherTimer smoothScrollTimer;
        private readonly List<ChatPerson> knownPeople = new();
        private bool isSending;
        private bool isSidebarVisible = true;
        private bool isMaximized;
        private Rect restoreBounds;
        private double smoothScrollTarget;
        private double smoothScrollStart;
        private DateTime smoothScrollStartedAt = DateTime.MinValue;
        private const double SmoothScrollDurationMs = 420;

        public ChatHistoryWindow(MainWindow parent)
        {
            InitializeComponent();
            parentPet = parent;
            Topmost = false;

            smoothScrollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            smoothScrollTimer.Tick += SmoothScrollTimer_Tick;

            ChatList.ItemsSource = DataManager.Data.History;
            BuildKnownPeople();
            RefreshThreadList();
            ApplyChatBackground();
            ShowChatPage(instant: true);

            Loaded += (_, _) => SmoothScrollToEnd(immediate: true);
        }

        private void Border_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;

            if (e.ClickCount == 2)
            {
                ToggleMaximizeRestore();
                return;
            }

            DragMove();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            parentPet.isBigChatOpen = false;
            if (parentPet.currentExclusiveWindow == this)
                parentPet.currentExclusiveWindow = null;
            Close();
        }

        private void BtnMinimize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void BtnMaximize_Click(object sender, RoutedEventArgs e)
        {
            ToggleMaximizeRestore();
        }

        private void BtnToggleSidebar_Click(object sender, RoutedEventArgs e)
        {
            isSidebarVisible = !isSidebarVisible;
            SidebarPane.Visibility = Visibility.Visible;
            AnimateSidebarWidth(isSidebarVisible ? 250 : 0);
            BtnToggleSidebar.Opacity = isSidebarVisible ? 1.0 : 0.72;
        }

        private async void BtnSend_Click(object sender, RoutedEventArgs e) => await SendMessage();

        private async void InputBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control)
            {
                int caret = InputBox.CaretIndex;
                InputBox.Text = InputBox.Text.Insert(caret, Environment.NewLine);
                InputBox.CaretIndex = caret + Environment.NewLine.Length;
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                await SendMessage();
            }
        }

        private void InputBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!isSending)
            {
                TypingStatus.Text = "";
                return;
            }
        }

        private async Task SendMessage()
        {
            if (isSending) return;

            string userText = InputBox.Text.Trim();
            if (string.IsNullOrEmpty(userText)) return;

            InputBox.Text = "";
            TypingStatus.Text = "";

            if (AstraLocalAgent.TryHandleImmediateLocalMessage(parentPet, userText, out _))
            {
                RefreshAfterMessages();
                parentPet.ChangeState(PetState.Happy);
                return;
            }

            if (!AstraBrain.CanUseCloudBrain() && AstraLocalAgent.TryHandleLocalMessage(parentPet, userText, out _))
            {
                RefreshAfterMessages();
                parentPet.ChangeState(PetState.Happy);
                return;
            }

            isSending = true;
            BtnSend.IsEnabled = false;
            DataManager.AddChatMessage("user", userText, "chat");
            RefreshAfterMessages();

            parentPet.ChangeState(PetState.Thinking);
            TypingStatus.Text = "Astra đang suy nghĩ, tớ sẽ quay lại ngay~";

            try
            {
                string reply = await AstraBrain.ThinkAndReply();
                if (AstraLocalAgent.TryExecuteToolProtocolReply(parentPet, reply, out string toolReply))
                    reply = toolReply;

                DataManager.AddChatMessage("assistant", reply, "cloud");
                parentPet.ChangeState(PetState.Happy);
            }
            finally
            {
                isSending = false;
                BtnSend.IsEnabled = true;
                TypingStatus.Text = "";
                RefreshAfterMessages();
                InputBox.Focus();
            }
        }

        private void BtnAttach_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Chọn file hoặc ảnh để gửi",
                Filter = "Tất cả file|*.*|Ảnh|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp|Văn bản|*.txt;*.md;*.json;*.cs;*.xaml"
            };

            if (dialog.ShowDialog(this) != true)
                return;

            string path = dialog.FileName;
            string fileName = Path.GetFileName(path);
            string message = IsImageFile(path)
                ? $"![{fileName}]({path})"
                : $"Đã gửi file: [{fileName}]({path})";

            DataManager.AddChatMessage("user", message, "attachment");
            RefreshAfterMessages();
        }

        private void BtnNewThread_Click(object sender, RoutedEventArgs e)
        {
            ShowNewChatPage();
        }

        private void KnownPeopleList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (KnownPeopleList.SelectedItem is not ChatPerson person)
                return;

            if (person.Name == "Astra" || person.Name == GetAstraDisplayName())
            {
                DataManager.CreateChatThread("Astra Chat");
                RefreshThreadList();
                ShowChatPage();
            }

            KnownPeopleList.SelectedItem = null;
        }

        private void TxtFriendSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            string query = TxtFriendSearch.Text.Trim();
            KnownPeopleList.ItemsSource = knownPeople
                .Where(p => string.IsNullOrWhiteSpace(query) || p.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        private void BtnAddFriend_Click(object sender, RoutedEventArgs e)
        {
            SidebarStatus.Text = "Thêm bạn sẽ được nối vào hệ thống tài khoản sau.";
        }

        private void BtnRequests_Click(object sender, RoutedEventArgs e)
        {
            SidebarStatus.Text = "Chưa có tin nhắn chờ.";
        }

        private void ThreadList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ThreadList.SelectedItem is not AstraChatThread thread)
                return;

            if (thread.Id != DataManager.Data.CurrentChatThreadId)
                DataManager.SwitchChatThread(thread.Id);

            ShowChatPage();
            RefreshAfterMessages();
            InputBox.Focus();
        }

        private void RefreshThreadList()
        {
            if (ThreadList == null) return;

            ThreadList.SelectionChanged -= ThreadList_SelectionChanged;
            ThreadList.ItemsSource = DataManager.Data.ChatThreads
                .OrderByDescending(t => t.UpdatedAt)
                .ToList();
            ThreadList.SelectedItem = DataManager.Data.ChatThreads.FirstOrDefault(t => t.Id == DataManager.Data.CurrentChatThreadId);
            ThreadList.SelectionChanged += ThreadList_SelectionChanged;
        }

        private void RefreshAfterMessages()
        {
            ChatList.Items.Refresh();
            RefreshThreadList();
            SmoothScrollToEnd();
        }

        private void ShowChatPage(bool instant = false)
        {
            ApplyAstraAlias();
            TxtChatSubtitle.Text = "Đang trò chuyện";
            AnimatePage(ChatPage, NewChatPage, instant);
        }

        private void ShowNewChatPage()
        {
            TxtChatTitle.Text = "Chat mới";
            TxtChatSubtitle.Text = "Chọn người để nhắn";
            TxtFriendSearch.Text = "";
            KnownPeopleList.ItemsSource = knownPeople;
            AnimatePage(NewChatPage, ChatPage, instant: false);
        }

        private static void AnimatePage(UIElement show, UIElement hide, bool instant)
        {
            hide.BeginAnimation(OpacityProperty, null);
            show.BeginAnimation(OpacityProperty, null);

            if (instant)
            {
                hide.Visibility = Visibility.Collapsed;
                hide.Opacity = 0;
                show.Visibility = Visibility.Visible;
                show.Opacity = 1;
                return;
            }

            var fadeOut = new DoubleAnimation(0, TimeSpan.FromMilliseconds(120)) { EasingFunction = new SineEase { EasingMode = EasingMode.EaseOut } };
            fadeOut.Completed += (_, _) => hide.Visibility = Visibility.Collapsed;
            hide.BeginAnimation(OpacityProperty, fadeOut);

            show.Visibility = Visibility.Visible;
            show.Opacity = 0;
            show.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(210))
            {
                BeginTime = TimeSpan.FromMilliseconds(70),
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseOut }
            });
        }

        private void AnimateSidebarWidth(double target)
        {
            double start = SidebarColumn.ActualWidth;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            DateTime startedAt = DateTime.Now;
            const double durationMs = 220;

            timer.Tick += (_, _) =>
            {
                double progress = Math.Min(1, (DateTime.Now - startedAt).TotalMilliseconds / durationMs);
                double eased = 1 - Math.Pow(1 - progress, 3);
                double width = start + (target - start) * eased;
                SidebarColumn.Width = new GridLength(width);

                if (progress >= 1)
                {
                    timer.Stop();
                    SidebarColumn.Width = new GridLength(target);
                    SidebarPane.Visibility = target <= 0 ? Visibility.Collapsed : Visibility.Visible;
                    HeaderChrome.CornerRadius = target <= 0 ? new CornerRadius(15, 15, 0, 0) : new CornerRadius(0, 15, 0, 0);
                }
            };

            timer.Start();
        }

        private void SmoothScrollToEnd(bool immediate = false)
        {
            ChatScroll.UpdateLayout();
            smoothScrollTarget = ChatScroll.ScrollableHeight;
            if (immediate)
            {
                ChatScroll.ScrollToEnd();
                return;
            }

            smoothScrollStart = ChatScroll.VerticalOffset;
            smoothScrollStartedAt = DateTime.Now;
            smoothScrollTimer.Stop();
            smoothScrollTimer.Start();
        }

        private void SmoothScrollTimer_Tick(object? sender, EventArgs e)
        {
            double elapsedMs = (DateTime.Now - smoothScrollStartedAt).TotalMilliseconds;
            double progress = Math.Clamp(elapsedMs / SmoothScrollDurationMs, 0, 1);
            double eased = progress < 0.5
                ? 4 * progress * progress * progress
                : 1 - Math.Pow(-2 * progress + 2, 3) / 2;

            ChatScroll.ScrollToVerticalOffset(smoothScrollStart + (smoothScrollTarget - smoothScrollStart) * eased);

            if (progress >= 1)
            {
                ChatScroll.ScrollToVerticalOffset(smoothScrollTarget);
                smoothScrollTimer.Stop();
            }
        }

        private void ChatScroll_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (ChatScroll.ScrollableHeight <= 0)
                return;

            e.Handled = true;
            ChatScroll.UpdateLayout();

            double baseOffset = smoothScrollTimer.IsEnabled ? smoothScrollTarget : ChatScroll.VerticalOffset;
            smoothScrollStart = ChatScroll.VerticalOffset;
            smoothScrollTarget = Math.Clamp(baseOffset - e.Delta * 0.85, 0, ChatScroll.ScrollableHeight);
            smoothScrollStartedAt = DateTime.Now;
            smoothScrollTimer.Stop();
            smoothScrollTimer.Start();
        }

        private void MarkdownText_Loaded(object sender, RoutedEventArgs e)
        {
            if (sender is not TextBlock textBlock)
                return;

            string raw = textBlock.Text ?? "";
            textBlock.Text = "";
            RenderMarkdown(textBlock, raw);
        }

        private static void RenderMarkdown(TextBlock textBlock, string raw)
        {
            textBlock.Inlines.Clear();
            string[] lines = raw.Replace("\r\n", "\n").Split('\n');

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                Match image = Regex.Match(line, @"^!\[(?<alt>[^\]]*)\]\((?<path>[^)]+)\)$");
                if (image.Success && File.Exists(image.Groups["path"].Value))
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(image.Groups["path"].Value, UriKind.Absolute);
                    bitmap.DecodePixelWidth = 360;
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();

                    textBlock.Inlines.Add(new InlineUIContainer(new System.Windows.Controls.Image
                    {
                        Source = bitmap,
                        MaxWidth = 360,
                        MaxHeight = 240,
                        Stretch = Stretch.Uniform,
                        Margin = new Thickness(0, 4, 0, 4)
                    }));
                }
                else
                {
                    AddInlineMarkdown(textBlock, line);
                }

                if (i < lines.Length - 1)
                    textBlock.Inlines.Add(new LineBreak());
            }
        }

        private static void AddInlineMarkdown(TextBlock textBlock, string line)
        {
            Regex tokenRegex = new(@"(\*\*(?<bold>.+?)\*\*)|(`(?<code>.+?)`)|(~~(?<strike>.+?)~~)|(\[(?<link>[^\]]+)\]\((?<url>[^)]+)\))");
            int index = 0;

            foreach (Match match in tokenRegex.Matches(line))
            {
                if (match.Index > index)
                    textBlock.Inlines.Add(new Run(line[index..match.Index]));

                if (match.Groups["bold"].Success)
                    textBlock.Inlines.Add(new Run(match.Groups["bold"].Value) { FontWeight = FontWeights.Bold });
                else if (match.Groups["code"].Success)
                    textBlock.Inlines.Add(new Run(match.Groups["code"].Value)
                    {
                        FontFamily = new System.Windows.Media.FontFamily("Consolas"),
                        Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(238, 241, 247))
                    });
                else if (match.Groups["strike"].Success)
                    textBlock.Inlines.Add(new Run(match.Groups["strike"].Value) { TextDecorations = TextDecorations.Strikethrough });
                else if (match.Groups["link"].Success)
                    textBlock.Inlines.Add(new Run(match.Groups["link"].Value) { Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(47, 50, 115)), FontWeight = FontWeights.Bold });

                index = match.Index + match.Length;
            }

            if (index < line.Length)
                textBlock.Inlines.Add(new Run(line[index..]));
        }

        private static bool IsImageFile(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext is ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp" or ".webp";
        }

        private void ThreadItem_RightClick(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if ((sender as FrameworkElement)?.DataContext is not AstraChatThread thread)
                return;

            WpfContextMenu menu = CreateAstraContextMenu(sender as FrameworkElement ?? this);
            menu.Items.Add(CreateMenuItem("Đổi tên cuộc trò chuyện", (_, _) => RenameThread(thread)));
            menu.Items.Add(CreateMenuItem("Xóa cuộc trò chuyện", (_, _) => DeleteThread(thread)));
            menu.IsOpen = true;
        }

        private void PersonHeader_RightClick(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;

            WpfContextMenu menu = CreateAstraContextMenu(sender as FrameworkElement ?? this);
            menu.Items.Add(CreateMenuItem("Đổi bí danh", (_, _) => RenameAstraAlias()));
            menu.Items.Add(CreateMenuItem("Ghim người này", (_, _) => SidebarStatus.Text = "Astra đã được ghim trong danh sách."));
            menu.Items.Add(CreateMenuItem("Tắt thông báo", (_, _) => SidebarStatus.Text = "Thông báo riêng cho Astra sẽ được nối vào hệ thống account sau."));
            menu.Items.Add(CreateMenuItem("Xem hồ sơ", (_, _) => SidebarStatus.Text = "Hồ sơ Astra sẽ mở tại đây khi module friends/account sẵn sàng."));
            menu.Items.Add(new Separator());
            menu.Items.Add(CreateMenuItem("Xóa bạn", (_, _) => SidebarStatus.Text = "Astra là người mặc định của app nên không thể xóa khỏi danh sách."));
            menu.Items.Add(CreateMenuItem("Chặn", (_, _) => SidebarStatus.Text = "Không thể chặn Astra trong bản nội bộ này."));
            menu.IsOpen = true;
        }

        private void ChatPage_RightClick(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;

            WpfContextMenu menu = CreateAstraContextMenu(ChatPage);
            menu.Items.Add(CreateMenuItem("Đổi nền phía mình...", (_, _) => ChooseChatBackground(applyBothSides: false)));
            menu.Items.Add(CreateMenuItem("Đổi nền cả hai phía...", (_, _) => ChooseChatBackground(applyBothSides: true)));
            menu.Items.Add(CreateMenuItem("Xóa nền chat", (_, _) => ClearChatBackground()));
            menu.IsOpen = true;
        }

        private void MessageBubble_RightClick(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if ((sender as FrameworkElement)?.DataContext is not Dictionary<string, string> message)
                return;

            WpfContextMenu menu = CreateAstraContextMenu(sender as FrameworkElement ?? this);
            menu.Items.Add(CreateMenuItem("Sao chép tin nhắn", (_, _) =>
            {
                if (message.TryGetValue("content", out string? content) && !string.IsNullOrEmpty(content))
                    WpfClipboard.SetText(content);
            }));
            menu.Items.Add(CreateMenuItem("Xóa tin nhắn", (_, _) => DeleteMessage(message)));
            menu.IsOpen = true;
        }

        private WpfContextMenu CreateAstraContextMenu(FrameworkElement owner)
        {
            return new WpfContextMenu
            {
                PlacementTarget = owner,
                Placement = PlacementMode.MousePoint,
                Background = new SolidColorBrush(WpfColor.FromRgb(253, 248, 226)),
                BorderBrush = new SolidColorBrush(WpfColor.FromRgb(47, 50, 115)),
                BorderThickness = new Thickness(1.6),
                Padding = new Thickness(4),
                MinWidth = 190
            };
        }

        private static WpfMenuItem CreateMenuItem(string header, RoutedEventHandler click)
        {
            var item = new WpfMenuItem
            {
                Header = header,
                Foreground = new SolidColorBrush(WpfColor.FromRgb(47, 50, 115)),
                Padding = new Thickness(12, 8, 18, 8),
                FontWeight = FontWeights.SemiBold
            };
            item.Click += click;
            return item;
        }

        private void RenameThread(AstraChatThread thread)
        {
            string? newTitle = ShowTextPrompt("Đổi tên chat", "Tên mới cho cuộc trò chuyện này:", thread.Title);
            if (string.IsNullOrWhiteSpace(newTitle))
                return;

            thread.Title = newTitle.Trim();
            thread.UpdatedAt = DateTime.Now;
            DataManager.SaveData();
            RefreshThreadList();
            SidebarStatus.Text = "Đã đổi tên cuộc trò chuyện.";
        }

        private void DeleteThread(AstraChatThread thread)
        {
            if (!AstraDialogWindow.Confirm("Xóa cuộc trò chuyện?", $"Xóa \"{thread.Title}\" khỏi lịch sử Big Chat?", "Xóa", "Giữ lại"))
                return;

            if (DataManager.Data.ChatThreads.Count <= 1)
            {
                thread.Messages.Clear();
                thread.Title = "Astra Chat";
                thread.UpdatedAt = DateTime.Now;
                DataManager.Data.CurrentChatThreadId = thread.Id;
            }
            else
            {
                DataManager.Data.ChatThreads.Remove(thread);
                if (DataManager.Data.CurrentChatThreadId == thread.Id)
                    DataManager.Data.CurrentChatThreadId = DataManager.Data.ChatThreads.OrderByDescending(t => t.UpdatedAt).First().Id;
            }

            DataManager.RebuildHistoryFromCurrentThread();
            DataManager.SaveData();
            RefreshAfterMessages();
            ShowChatPage();
            SidebarStatus.Text = "Đã xóa cuộc trò chuyện.";
        }

        private void DeleteMessage(Dictionary<string, string> visibleMessage)
        {
            if (!visibleMessage.TryGetValue("content", out string? content))
                return;

            visibleMessage.TryGetValue("role", out string? role);
            AstraChatThread thread = DataManager.GetCurrentChatThread();
            AstraChatMessage? message = thread.Messages
                .LastOrDefault(m => string.Equals(m.Role, role, StringComparison.OrdinalIgnoreCase) && m.Content == content);

            if (message == null)
                return;

            thread.Messages.Remove(message);
            thread.UpdatedAt = DateTime.Now;
            DataManager.RebuildHistoryFromCurrentThread();
            DataManager.SaveData();
            RefreshAfterMessages();
            SidebarStatus.Text = "Đã xóa tin nhắn.";
        }

        private void RenameAstraAlias()
        {
            string currentName = GetAstraDisplayName();
            string? alias = ShowTextPrompt("Đổi bí danh", "Cậu muốn gọi Astra là gì trong Big Chat?", currentName);
            if (string.IsNullOrWhiteSpace(alias))
                return;

            DataManager.Data.Facts["__AstraAlias"] = alias.Trim();
            DataManager.SaveData();
            ApplyAstraAlias();
            BuildKnownPeople();
            SidebarStatus.Text = "Đã đổi bí danh.";
        }

        private void ChooseChatBackground(bool applyBothSides)
        {
            var dialog = new WpfOpenFileDialog
            {
                Title = "Chọn ảnh nền cho Big Chat",
                Filter = "Ảnh|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp|Tất cả file|*.*"
            };

            if (dialog.ShowDialog(this) != true)
                return;

            DataManager.Data.AgentConfig.BigChatBackgroundPath = dialog.FileName;
            DataManager.Data.AgentConfig.BigChatBackgroundAppliesToBothSides = applyBothSides;
            DataManager.SaveData();
            ApplyChatBackground();
            SidebarStatus.Text = applyBothSides ? "Đã đổi nền cho cả hai phía." : "Đã đổi nền phía mình.";
        }

        private void ClearChatBackground()
        {
            DataManager.Data.AgentConfig.BigChatBackgroundPath = "";
            DataManager.Data.AgentConfig.BigChatBackgroundAppliesToBothSides = false;
            DataManager.SaveData();
            ApplyChatBackground();
            SidebarStatus.Text = "Đã xóa nền chat.";
        }

        private void ApplyChatBackground()
        {
            if (ChatPage == null)
                return;

            string path = DataManager.Data.AgentConfig.BigChatBackgroundPath;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                ChatPage.Background = new SolidColorBrush(WpfColor.FromRgb(253, 248, 226));
                return;
            }

            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(path, UriKind.Absolute);
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                bitmap.Freeze();

                ChatPage.Background = new ImageBrush(bitmap)
                {
                    Stretch = Stretch.UniformToFill,
                    AlignmentX = AlignmentX.Center,
                    AlignmentY = AlignmentY.Center,
                    Opacity = 0.22
                };
            }
            catch
            {
                ChatPage.Background = new SolidColorBrush(WpfColor.FromRgb(253, 248, 226));
            }
        }

        private string GetAstraDisplayName()
        {
            return DataManager.Data.Facts.TryGetValue("__AstraAlias", out string? alias) && !string.IsNullOrWhiteSpace(alias)
                ? alias.Trim()
                : "Astra";
        }

        private void ApplyAstraAlias()
        {
            string name = GetAstraDisplayName();
            TxtChatTitle.Text = name;
            AstraPersonName.Text = name;
        }

        private string? ShowTextPrompt(string title, string message, string currentValue)
        {
            string? result = null;
            var dialog = new Window
            {
                Title = title,
                Width = 440,
                SizeToContent = SizeToContent.Height,
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = WpfBrushes.Transparent,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize
            };

            var card = new Border
            {
                Background = new SolidColorBrush(WpfColor.FromRgb(253, 248, 226)),
                BorderBrush = new SolidColorBrush(WpfColor.FromRgb(47, 50, 115)),
                BorderThickness = new Thickness(3),
                CornerRadius = new CornerRadius(18),
                Padding = new Thickness(22),
                Margin = new Thickness(12),
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    BlurRadius = 18,
                    ShadowDepth = 5,
                    Opacity = 0.28,
                    Color = WpfColor.FromRgb(47, 50, 115)
                }
            };

            var layout = new StackPanel();
            layout.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 20,
                FontWeight = FontWeights.Black,
                Foreground = new SolidColorBrush(WpfColor.FromRgb(47, 50, 115))
            });
            layout.Children.Add(new TextBlock
            {
                Text = message,
                FontSize = 14,
                Foreground = new SolidColorBrush(WpfColor.FromRgb(51, 51, 51)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 10, 0, 12)
            });

            var input = new WpfTextBox
            {
                Text = currentValue,
                MinHeight = 38,
                FontSize = 15,
                Padding = new Thickness(10, 7, 10, 7),
                Background = new SolidColorBrush(WpfColor.FromRgb(255, 253, 244)),
                BorderBrush = new SolidColorBrush(WpfColor.FromRgb(159, 178, 212)),
                BorderThickness = new Thickness(1.4)
            };
            layout.Children.Add(input);

            var buttons = new StackPanel
            {
                Orientation = WpfOrientation.Horizontal,
                HorizontalAlignment = WpfHorizontalAlignment.Right,
                Margin = new Thickness(0, 18, 0, 0)
            };

            WpfButton cancel = CreatePromptButton("Hủy", primary: false);
            cancel.Click += (_, _) => dialog.Close();
            WpfButton save = CreatePromptButton("Lưu", primary: true);
            save.Click += (_, _) =>
            {
                result = input.Text.Trim();
                dialog.DialogResult = true;
            };
            buttons.Children.Add(cancel);
            buttons.Children.Add(save);
            layout.Children.Add(buttons);

            card.Child = layout;
            dialog.Content = card;
            dialog.Loaded += (_, _) =>
            {
                input.Focus();
                input.SelectAll();
            };
            dialog.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    dialog.Close();
                }
                else if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    result = input.Text.Trim();
                    dialog.DialogResult = true;
                }
            };
            card.MouseLeftButtonDown += (_, e) =>
            {
                if (e.ChangedButton == MouseButton.Left)
                    dialog.DragMove();
            };

            dialog.ShowDialog();
            return string.IsNullOrWhiteSpace(result) ? null : result;
        }

        private static WpfButton CreatePromptButton(string text, bool primary)
        {
            return new WpfButton
            {
                Content = text,
                MinWidth = 84,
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
        }

        private void BuildKnownPeople()
        {
            knownPeople.Clear();
            string astraName = GetAstraDisplayName();
            knownPeople.Add(new ChatPerson(astraName, "Trợ lý trong hệ sinh thái Astra", "assets/astra.jpg"));
            KnownPeopleList.ItemsSource = knownPeople;
            if (AstraPersonName != null)
                AstraPersonName.Text = astraName;
        }

        private void ResizeEdge_DragDelta(object sender, DragDeltaEventArgs e)
        {
            if (isMaximized || sender is not FrameworkElement element)
                return;

            string edge = element.Tag as string ?? "";

            if (edge.Contains("Right"))
                Width = Math.Max(MinWidth, Width + e.HorizontalChange);
            if (edge.Contains("Bottom"))
                Height = Math.Max(MinHeight, Height + e.VerticalChange);
            if (edge.Contains("Left"))
                ResizeFromLeft(e.HorizontalChange);
            if (edge.Contains("Top"))
                ResizeFromTop(e.VerticalChange);
        }

        private void ToggleMaximizeRestore()
        {
            if (isMaximized)
            {
                BeginAnimation(LeftProperty, new DoubleAnimation(restoreBounds.Left, TimeSpan.FromMilliseconds(180)));
                BeginAnimation(TopProperty, new DoubleAnimation(restoreBounds.Top, TimeSpan.FromMilliseconds(180)));
                BeginAnimation(WidthProperty, new DoubleAnimation(restoreBounds.Width, TimeSpan.FromMilliseconds(180)));
                BeginAnimation(HeightProperty, new DoubleAnimation(restoreBounds.Height, TimeSpan.FromMilliseconds(180)));
                isMaximized = false;
                BtnMaximize.Content = "□";
                return;
            }

            restoreBounds = new Rect(Left, Top, Width, Height);
            Rect workArea = SystemParameters.WorkArea;
            isMaximized = true;
            BtnMaximize.Content = "❐";

            BeginAnimation(LeftProperty, new DoubleAnimation(workArea.Left + 6, TimeSpan.FromMilliseconds(190)));
            BeginAnimation(TopProperty, new DoubleAnimation(workArea.Top + 6, TimeSpan.FromMilliseconds(190)));
            BeginAnimation(WidthProperty, new DoubleAnimation(Math.Max(MinWidth, workArea.Width - 12), TimeSpan.FromMilliseconds(190)));
            BeginAnimation(HeightProperty, new DoubleAnimation(Math.Max(MinHeight, workArea.Height - 12), TimeSpan.FromMilliseconds(190)));
        }

        private void ResizeFromLeft(double horizontalChange)
        {
            double oldWidth = Width;
            double newWidth = Math.Max(MinWidth, oldWidth - horizontalChange);
            double widthDelta = oldWidth - newWidth;

            Left += widthDelta;
            Width = newWidth;
        }

        private void ResizeFromTop(double verticalChange)
        {
            double oldHeight = Height;
            double newHeight = Math.Max(MinHeight, oldHeight - verticalChange);
            double heightDelta = oldHeight - newHeight;

            Top += heightDelta;
            Height = newHeight;
        }

        private sealed record ChatPerson(string Name, string Subtitle, string AvatarPath);
    }
}
