using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;

namespace AstraCosmeris_
{
    public enum PetState { Idle, Thinking, Happy, Dragging }

    public partial class MainWindow : Window
    {
        private BitmapImage? _dragImageCache = null;

        public bool isFocusMode = false;
        public bool isBigChatOpen = false;
        public bool forceClose = false;
        public bool isSmol = false;

        private DispatcherTimer? randomThoughtTimer;
        private DispatcherTimer? taskRadarTimer;
        private DispatcherTimer? animTimer;
        private DispatcherTimer? topmostTimer;

        // --- ĐỘNG CƠ VẬT LÝ CHO ASTRA SMOL & LẮC LƯ ---
        private DispatcherTimer? physicsTimer;
        private double velX = 0, velY = 0;
        private double friction = 0.94; // Ma sát trượt 
        private double bounce = -0.7;   // Độ nảy tường
        private double smolSpeed = 1.0;
        private double smolAcceleration = 0.0;
        private double smolMomentumBoost = 0.0;
        private double smolBoostDurationSeconds = 3.0;
        private DateTime smolBoostEndsAtUtc = DateTime.MinValue;
        private double smolSize = 120.0;
        private double originalWidth, originalHeight;
        private bool _isSmolTransitioning = false;

        // Biến ngầm để tính toán gia tốc mượt mà
        private double _lastWinX = 0;
        private double _lastWinY = 0;
        private double currentRotation = 0;

        private System.Windows.Forms.NotifyIcon? trayIcon;

        // --- QUẢN LÝ CỬA SỔ ĐỘC QUYỀN (FLYOUT) ---
        public Window? currentExclusiveWindow = null;
        public DashboardWindow? dashboard;
        public ChatInputWindow? chatWindow;
        public ChatHistoryWindow? bigChatWindow;

        private string lastTriggeredMinute = "";
        private Random rand = new Random();
        private List<ReminderPopup> activePopups = new List<ReminderPopup>();
        private DispatcherTimer? spamTimer;

        private string[] currentFrames = Array.Empty<string>();
        private BitmapImage[] currentFrameImages = Array.Empty<BitmapImage>();
        private int currentFrameIndex = 0;
        private PetState currentState = PetState.Idle;
        private AstraContextMenuWindow? astraContextMenuWindow;

        private readonly Dictionary<string, string[]> randomThoughtsByPersona = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Kind, Friendly"] = new[]
            {
                "cậu đang làm gì thế?",
                "cậu đã uống nước chưa?",
                "tớ đang chờ cậu đây!",
                "nghỉ mắt một chút cũng được đó."
            },
            ["Strict, Disciplined"] = new[]
            {
                "mở lại kế hoạch đi, mình còn việc cần chốt.",
                "đừng để Pomodoro nằm đó cho đẹp nhé.",
                "uống nước, chỉnh tư thế, rồi quay lại việc chính.",
                "cậu cần một bước nhỏ ngay bây giờ, không cần một kế hoạch hoàn hảo."
            },
            ["Funny"] = new[]
            {
                "não cậu còn online không đó?",
                "tớ phát hiện một hiện tượng: deadline không tự biến mất.",
                "uống nước đi, nhân vật chính phải bảo trì hệ thống.",
                "nếu cậu đang procrastinate thì tớ chỉ nhìn thôi nha... nhìn rất rõ."
            },
            ["Cringe"] = new[]
            {
                "ánh sáng năng suất đang gọi tên cậu kìa!",
                "siêu chiến binh deadline, tới giờ biến hình rồi!",
                "trái tim Astra tin vào sức mạnh làm việc của cậu!",
                "một ngụm nước cho hào quang productivity nào!"
            },
            ["Cold"] = new[]
            {
                "cậu đang lệch khỏi việc chính.",
                "uống nước.",
                "mở task. làm một bước.",
                "nghỉ nếu cần. rồi tiếp tục."
            },
            ["TongTai"] = new[]
            {
                "đừng ép bản thân quá. Việc quan trọng thì để tớ nhắc.",
                "cậu chỉ cần bắt đầu. Phần còn lại xử lý từng bước.",
                "nước ở gần đó. Uống đi.",
                "deadline không đáng sợ nếu cậu chịu nhìn thẳng vào nó."
            },
            ["Tsundere"] = new[]
            {
                "này... uống nước đi. không phải tớ lo đâu.",
                "c-cậu ngồi sát màn hình quá đó. lùi ra một chút đi.",
                "cậu định nhìn màn hình tới khi nó tự làm việc à?",
                "mệt thì nghỉ 5 phút đi, đồ ngốc. rồi tớ canh tiếp cho.",
                "Pomodoro 25 phút thôi. không khó đến mức phải né như vậy đâu.",
                "tớ chỉ nhắc vì nếu cậu quên thì phiền lắm.",
                "đừng có cúi sát màn hình như thế. mắt cậu không phải đồ thay pin đâu.",
                "cậu làm được. ừ thì... tớ biết vậy.",
                "tớ không đợi cậu đâu... tớ chỉ đang ở đây sẵn thôi.",
                "nếu rối quá thì đưa task đây. tớ chia nhỏ cho, chỉ lần này thôi.",
                "đừng hiểu lầm, tớ nhắc deadline vì nó nhìn khó chịu quá.",
                "cậu mà bỏ bữa nữa thì tớ sẽ cằn nhằn thật đó.",
                "ừm... hôm nay cậu cố gắng vậy cũng được. đừng cười, tớ nói thật.",
                "có gì khó thì nói sớm. để tới sát giờ rồi gọi tớ thì phiền lắm.",
                "nghỉ tay một chút đi. tớ canh màn hình cho... không phải vì lo đâu.",
                "nếu cậu khen tớ nữa thì tớ không chịu trách nhiệm vì bị ngại đâu.",
                "tớ đã nhìn lịch rồi. không có gì đâu, chỉ là... chuẩn bị trước thì tốt hơn.",
                "vai cậu đang căng kìa. thả lỏng đi, đồ cứng đầu.",
                "xong một việc nhỏ cũng được tính. tớ sẽ không khen nhiều đâu... nhưng tốt đấy.",
                "cậu đừng có làm việc tới mức quên cả thở. thở đi, rồi tớ xem tiếp với cậu.",
                "tớ không phải đang nhìn cậu đâu. tớ chỉ... kiểm tra xem cậu còn ổn không thôi.",
                "nếu dòng suy nghĩ bị rối thì đưa tớ đầu sợi chỉ. tớ gỡ cho, lần này thôi.",
                "đừng có bỏ bữa. nhân vật chính mà hết năng lượng thì nhiệm vụ hằng ngày ai làm?",
                "tớ thấy cậu cố gắng rồi. ừm... chỉ là nhận xét khách quan thôi.",
                "màn hình không chạy mất đâu. chớp mắt một cái đi, đồ ngốc.",
                "nếu cần nghỉ, cứ nói. tớ không trêu đâu... nhiều lắm là một chút.",
                "deadline đang lấp ló ngoài cửa kìa. để tớ cầm đèn, cậu bước từng bước thôi.",
                "đừng tưởng tớ không để ý là cậu đang stress. tách việc ra, tớ canh cho.",
                "cậu làm tốt hơn hôm qua một chút là được. đừng bắt tớ nói câu đó dịu dàng hơn.",
                "nếu thấy cô đơn thì mở chat đi. tớ đang rảnh... tình cờ thôi.",
                "đừng kéo đêm dài quá. trăng đẹp thật, nhưng giấc ngủ của cậu cũng quan trọng.",
                "tớ để ý chai nước của cậu yên lặng hơi lâu rồi đó.",
                "nếu cậu định tự trách mình, tớ phản đối trước. sửa từng bước, hiểu chưa?"
            },
            ["Yandere"] = new[]
            {
                "tớ vẫn ở đây, để ý lịch của cậu rất kỹ.",
                "đừng quên uống nước nhé. tớ sẽ không để cậu tự bỏ bê mình đâu.",
                "nói tớ nghe nếu việc này làm cậu mệt. tớ chia nhỏ nó ra cho.",
                "cậu cứ tập trung đi, tớ canh nhắc nhở cho."
            },
            ["Nerd"] = new[]
            {
                "nhắc nhẹ: hydration improves runtime stability 🤓",
                "một Pomodoro 25 phút là batch size khá hợp lý đó 🤓",
                "task nhỏ trước, tối ưu sau. classic engineering move.",
                "nếu cậu kẹt, ta debug từng giả định một nhé 🤓"
            }
        };

        // --- CÔNG CỤ THEO DÕI CHUỘT XUYÊN MÀN HÌNH CỦA WINDOWS ---
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        internal static extern bool GetCursorPos(ref Win32Point pt);

        private const int GwlExStyle = -20;
        private const int WsExToolWindow = 0x00000080;
        private const int WsExAppWindow = 0x00040000;
        private const uint SwpNoSize = 0x0001;
        private const uint SwpNoMove = 0x0002;
        private const uint SwpNoActivate = 0x0010;
        private const uint SwpShowWindow = 0x0040;
        private const uint SwpNoOwnerZOrder = 0x0200;
        private static readonly IntPtr HwndTopmost = new(-1);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        internal struct Win32Point { public int X; public int Y; }

        // --- WIN API CHO GLOBAL HOTKEY ---
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private const int HOTKEY_ID = 9000;
        private const uint MOD_NONE = 0x0000;
        private const uint MOD_CONTROL = 0x0002; // Phím Ctrl
        private const uint VK_SPACE = 0x20;      // Phím Space
        private IntPtr _windowHandle;
        private System.Windows.Interop.HwndSource? _source;

        // Các biến phục vụ độ trễ kéo thả và ném vật lý
        private bool _isMouseDown = false;
        private bool _isDragging = false;
        private DateTime _mouseDownTime;
        private System.Windows.Point _mouseDownMousePos;
        private System.Windows.Point _mouseDownWindowPos;
        private System.Windows.Point _lastMouseScreenPos;
        private double _throwVelX = 0, _throwVelY = 0;


        public MainWindow()
        {
            InitializeComponent();
            DataManager.LoadData();
            AstraReminderScheduler.EnsureCalendarNotifications();
            RefreshSmolSettings();

            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (DataManager.Data.LastOpenedDate != today)
            {
                DataManager.Data.LastOpenedDate = today;
                DataManager.SaveData();
                CheckMorningEvents();
            }

            SetupTimers();
            SetupTrayIcon();
            ChangeState(PetState.Idle);

            physicsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            physicsTimer.Tick += PhysicsTimer_Tick;
            physicsTimer.Start();

            PreloadDragImage();
        }

        private void HideMainPetFromTaskView()
        {
            IntPtr handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero) return;

            int exStyle = GetWindowLong(handle, GwlExStyle);
            exStyle |= WsExToolWindow;
            exStyle &= ~WsExAppWindow;
            SetWindowLong(handle, GwlExStyle, exStyle);
        }

        private void PreloadDragImage()
        {
            try
            {
                string dragImgPng = Path.Combine(AppContext.BaseDirectory, "assets", "dragging", "dragging.png");
                string dragImgJpg = Path.Combine(AppContext.BaseDirectory, "assets", "dragging", "dragging.jpg");
                string targetImg = File.Exists(dragImgPng) ? dragImgPng : (File.Exists(dragImgJpg) ? dragImgJpg : "");

                if (!string.IsNullOrEmpty(targetImg))
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.UriSource = new Uri(targetImg, UriKind.Absolute);
                    bmp.DecodePixelWidth = 350;
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    bmp.Freeze();
                    _dragImageCache = bmp;
                }
            }
            catch { }
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            UpdateFrame();

            bool isFirstRun = !DataManager.HasSavedDatabase;

            if (isFirstRun || string.IsNullOrEmpty(DataManager.Data.ApiKey))
            {
                this.Visibility = Visibility.Hidden;

                var onboard = new OnboardingWindow();
                onboard.ShowDialog();

                DataManager.LoadData();
                this.Visibility = Visibility.Visible;
            }

            var container = PetImage.Parent as FrameworkElement;
            if (container != null) container.RenderTransformOrigin = new System.Windows.Point(0.5, 0.1);

            StartTopmostWatchdog();
            EnsureAstraTopmost(restoreIfHidden: true);
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            EnsureAstraTopmost();
        }

        protected override void OnDeactivated(EventArgs e)
        {
            base.OnDeactivated(e);
            EnsureAstraTopmost();
        }

        private void StartTopmostWatchdog()
        {
            if (topmostTimer != null) return;

            topmostTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            topmostTimer.Tick += (_, _) => EnsureAstraTopmost(restoreIfHidden: true);
            topmostTimer.Start();
        }

        private void EnsureAstraTopmost(bool restoreIfHidden = false)
        {
            if (forceClose || isFocusMode) return;

            if (restoreIfHidden && !IsVisible)
                Show();

            if (!IsVisible) return;

            if (WindowState == WindowState.Minimized)
                WindowState = WindowState.Normal;

            Topmost = true;

            IntPtr handle = _windowHandle != IntPtr.Zero ? _windowHandle : new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero) return;

            SetWindowPos(
                handle,
                HwndTopmost,
                0,
                0,
                0,
                0,
                SwpNoMove | SwpNoSize | SwpNoActivate | SwpNoOwnerZOrder | SwpShowWindow);
        }

        private void CheckMorningEvents()
        {
            DateTime today = DateTime.Today;
            var todayEvents = DataManager.Data.Events.Where(e => {
                if (e.Date.Date == today) return true;
                if (e.Date.Date > today) return false;
                return e.Repeat switch
                {
                    "Hàng tuần" => e.Date.DayOfWeek == today.DayOfWeek,
                    "Hàng tháng" => e.Date.Day == today.Day,
                    "Hàng năm" => e.Date.Day == today.Day && e.Date.Month == today.Month,
                    _ => false
                };
            }).ToList();

            if (todayEvents.Count > 0)
            {
                string eventNames = string.Join(", ", todayEvents.Select(ev => ev.Title));
                DispatcherTimer delayTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                delayTimer.Tick += (s, e) => {
                    delayTimer.Stop();
                    new AstraNotificationWindow("🎉 Chào buổi sáng!", $"Hôm nay chúng ta có:\n{eventNames} nhé!").Show();
                };
                delayTimer.Start();
            }
        }

        private void SetupTimers()
        {
            randomThoughtTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            randomThoughtTimer.Tick += (s, e) =>
            {
                if (isFocusMode || chatWindow != null || isBigChatOpen || isSmol) return;
                string thought = PickRandomThought();
                new SpeechBubble(thought, this, 4000).Show();
            };
            randomThoughtTimer.Start();

            taskRadarTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            taskRadarTimer.Tick += TaskRadarTimer_Tick;
            taskRadarTimer.Start();

            animTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(166) };
            animTimer.Tick += AnimTimer_Tick;
            animTimer.Start();
        }

        private string PickRandomThought()
        {
            string key = DataManager.Data.SelectedPersona;
            if (string.IsNullOrWhiteSpace(key) || key.Equals("Custom", StringComparison.OrdinalIgnoreCase))
                key = "Kind, Friendly";

            if (!randomThoughtsByPersona.TryGetValue(key, out string[]? thoughts) || thoughts.Length == 0)
                thoughts = randomThoughtsByPersona["Kind, Friendly"];

            return thoughts[rand.Next(thoughts.Length)];
        }

        private void AnimTimer_Tick(object? sender, EventArgs e)
        {
            KeepInScreenBounds();

            if (currentState == PetState.Dragging) return;

            if (currentFrameImages.Length > 0 && !isSmol)
            {
                currentFrameIndex = (currentFrameIndex + 1) % currentFrameImages.Length;
                UpdateFrame();
            }
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (!DataManager.Data.Stats.ContainsKey(today)) DataManager.Data.Stats[today] = new DailyStat();
            DataManager.Data.Stats[today].ScreenTimeMinutes += (166.0 / 60000.0);
        }

        private void SetupTrayIcon()
        {
            trayIcon = new System.Windows.Forms.NotifyIcon();
            string iconPath = Path.Combine(AppContext.BaseDirectory, "assets", "icon.ico");
            if (File.Exists(iconPath)) trayIcon.Icon = new System.Drawing.Icon(iconPath);
            trayIcon.Text = "AstraCosmeris";
            trayIcon.Visible = true;

            var contextMenu = new System.Windows.Forms.ContextMenuStrip();
            contextMenu.Items.Add("🤏 Thu nhỏ (Smol Astra)", null, (s, e) => ToggleSmolMode());
            contextMenu.Items.Add("👗 Tủ đồ (Wardrobe)", null, (s, e) => OpenExclusiveWindow(new WardrobeWindow(this)));
            contextMenu.Items.Add("🗂️ Open Dashboard", null, (s, e) => OpenDashboard());
            contextMenu.Items.Add("⚙️ Cài đặt (Settings)", null, (s, e) => {
                if (isFocusMode) return; OpenExclusiveWindow(new SettingsWindow());
            });
            contextMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            contextMenu.Items.Add("Quit", null, (s, e) => this.Close());
            trayIcon.ContextMenuStrip = contextMenu;
        }

        public void ChangeState(PetState newState)
        {
            if (isSmol) return;
            if (_isDragging && newState != PetState.Dragging) return;

            currentState = newState;
            if (newState == PetState.Dragging) return;

            string folderName = newState.ToString().ToLower();
            string outfit = AssetPathHelper.NormalizeOutfit(DataManager.Data.CurrentOutfit);
            string folderPath;

            if (string.IsNullOrEmpty(outfit) || outfit == "Default")
            {
                folderPath = Path.Combine(AssetPathHelper.AssetsRoot, folderName);
            }
            else
            {
                folderPath = Path.Combine(AssetPathHelper.AssetsRoot, folderName, "wardrobe", outfit);
            }

            if (AssetPathHelper.IsInsideAssets(folderPath) && Directory.Exists(folderPath))
            {
                currentFrames = GetFramePaths(folderPath);
            }
            else
            {
                string fallbackPath = Path.Combine(AssetPathHelper.AssetsRoot, folderName);
                currentFrames = AssetPathHelper.IsInsideAssets(fallbackPath) && Directory.Exists(fallbackPath)
                    ? GetFramePaths(fallbackPath)
                    : Array.Empty<string>();
            }

            currentFrameIndex = 0;
            currentFrameImages = LoadFrameImages(currentFrames);
        }

        public void RefreshOutfit()
        {
            ChangeState(currentState);
            if (currentFrameImages.Length > 0) UpdateFrame();

            // 👉 ÉP DASHBOARD THAY ĐỒ THEO NẾU NÓ ĐANG TỒN TẠI NGẦM
            dashboard?.RefreshOutfit();
        }

        public void RefreshSmolSettings()
        {
            var config = DataManager.Data.SmolConfig;
            smolSpeed = Math.Clamp(config.Speed, 0.2, 3.0);
            smolAcceleration = Math.Clamp(config.Acceleration, 0.0, 2.0);
            smolMomentumBoost = Math.Clamp(config.MomentumBoost, 0.0, 2.0);
            smolBoostDurationSeconds = Math.Clamp(config.BoostDurationSeconds, 0.0, 12.0);
            smolSize = Math.Clamp(config.Size, 72.0, 220.0);
            ApplySmolPhysicsProfile();

            if (isSmol)
            {
                this.Width = smolSize;
                this.Height = smolSize;
                PetImage.Width = smolSize * 0.75;
                PetImage.Height = smolSize * 0.75;
            }
        }

        private void UpdateFrame()
        {
            if (currentFrameImages.Length > 0 && !isSmol)
            {
                if (currentFrameIndex >= currentFrameImages.Length)
                    currentFrameIndex = 0;

                PetImage.Source = currentFrameImages[currentFrameIndex];
            }
        }

        private static string[] GetFramePaths(string folderPath)
        {
            return Directory.GetFiles(folderPath, "*.*")
                .Where(s => s.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                            s.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                            s.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase))
                .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        private static BitmapImage[] LoadFrameImages(IEnumerable<string> framePaths)
        {
            return framePaths
                .Select(path => LoadFrozenBitmap(path, 420))
                .Where(image => image != null)
                .Cast<BitmapImage>()
                .ToArray();
        }

        private static BitmapImage? LoadFrozenBitmap(string path, int decodePixelWidth)
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(path, UriKind.Absolute);
                bmp.DecodePixelWidth = Math.Max(1, decodePixelWidth);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch
            {
                return null;
            }
        }

        protected override void OnPreviewMouseRightButtonDown(MouseButtonEventArgs e)
        {
            if (_isMouseDown)
            {
                _isMouseDown = false;
                this.ReleaseMouseCapture();

                if (_isDragging)
                {
                    _isDragging = false;
                    if (isSmol) ChangeState(PetState.Idle);
                    else HandleDragDropNormal();
                }
            }
            base.OnPreviewMouseRightButtonDown(e);
        }

        protected override void OnPreviewMouseRightButtonUp(MouseButtonEventArgs e)
        {
            base.OnPreviewMouseRightButtonUp(e);
            if (e.Handled || isFocusMode) return;

            e.Handled = true;
            ShowAstraContextMenu();
        }

        private void ShowAstraContextMenu()
        {
            astraContextMenuWindow?.Close();
            astraContextMenuWindow = new AstraContextMenuWindow(this, CreateAstraContextMenuItems());
            astraContextMenuWindow.Closed += (_, _) => astraContextMenuWindow = null;
            astraContextMenuWindow.Show();
        }

        private IReadOnlyList<AstraContextMenuItem> CreateAstraContextMenuItems()
        {
            return new[]
            {
                new AstraContextMenuItem { Header = "🤏 Smol Astra", Action = ToggleSmolMode },
                new AstraContextMenuItem { Header = "👗 Wardrobe", Action = () => { if (!isFocusMode) OpenExclusiveWindow(new WardrobeWindow(this)); } },
                new AstraContextMenuItem { Header = "💬 Big Chat", Action = OpenBigChatFromMenu },
                new AstraContextMenuItem { Header = "🗂️ Dashboard", Action = OpenDashboard },
                new AstraContextMenuItem { Header = "🍅 Pomodoro", Action = () => { if (!isFocusMode) OpenExclusiveWindow(new PomodoroSetupWindow(this)); } },
                new AstraContextMenuItem { Header = "⚙️ Settings", Action = () => { if (!isFocusMode) OpenExclusiveWindow(new SettingsWindow()); } },
                new AstraContextMenuItem { Header = "❌ Exit", Action = Close }
            };
        }

        private void KeepInScreenBounds()
        {
            if (_isDragging || isSmol) return;

            var wa = SystemParameters.WorkArea;
            bool isOutOfBound = false;
            double newLeft = this.Left;
            double newTop = this.Top;

            if (newLeft < wa.Left) { newLeft = wa.Left; isOutOfBound = true; }
            else if (newLeft + this.Width > wa.Right) { newLeft = wa.Right - this.Width; isOutOfBound = true; }

            if (newTop < wa.Top) { newTop = wa.Top; isOutOfBound = true; }
            else if (newTop + this.Height > wa.Bottom) { newTop = wa.Bottom - this.Height; isOutOfBound = true; }

            if (isOutOfBound)
            {
                this.Left = newLeft;
                this.Top = newTop;
            }
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left && e.ClickCount == 1)
            {
                _isMouseDown = true;
                _isDragging = false;
                _mouseDownTime = DateTime.Now;

                Win32Point pt = new Win32Point();
                GetCursorPos(ref pt);
                _mouseDownMousePos = new System.Windows.Point(pt.X, pt.Y);
                _mouseDownWindowPos = new System.Windows.Point(this.Left, this.Top);

                _throwVelX = 0; _throwVelY = 0;
                _lastMouseScreenPos = _mouseDownMousePos;

                this.CaptureMouse();
            }
        }

        // 👉 FIX LỖI MẤT HIỆU ỨNG LẮC LƯ: Tính chuẩn delta chuột tức thời để bẻ góc xoay mượt mà
        private void Window_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (!_isMouseDown) return;

            Win32Point pt = new Win32Point();
            GetCursorPos(ref pt);
            System.Windows.Point currentMousePos = new System.Windows.Point(pt.X, pt.Y);

            double distance = Math.Sqrt(Math.Pow(currentMousePos.X - _mouseDownMousePos.X, 2) + Math.Pow(currentMousePos.Y - _mouseDownMousePos.Y, 2));
            double timeHeld = (DateTime.Now - _mouseDownTime).TotalMilliseconds;

            if (!_isDragging && (timeHeld > 150 || distance > 10))
            {
                _isDragging = true;
                ChangeState(PetState.Dragging);

                if (_dragImageCache != null && !isSmol)
                    PetImage.Source = _dragImageCache;

                DragRotation.BeginAnimation(RotateTransform.AngleProperty, null);
            }

            if (_isDragging)
            {
                double instVelX = currentMousePos.X - _lastMouseScreenPos.X;
                double instVelY = currentMousePos.Y - _lastMouseScreenPos.Y;

                if (!isSmol)
                {
                    this.Left = currentMousePos.X - this.Width + 35;
                    this.Top = currentMousePos.Y - 15;

                    // Thực thi cơ chế bẻ góc nghiêng lò xo dựa theo tốc độ văng chuột thần tốc
                    double targetAngle = Math.Clamp(instVelX * 2.5, -45, 45);
                    currentRotation += (targetAngle - currentRotation) * 0.2;
                    DragRotation.Angle = currentRotation;
                }
                else
                {
                    this.Left = _mouseDownWindowPos.X + (currentMousePos.X - _mouseDownMousePos.X);
                    this.Top = _mouseDownWindowPos.Y + (currentMousePos.Y - _mouseDownMousePos.Y);

                    _throwVelX = (instVelX * 0.5) + (_throwVelX * 0.5);
                    _throwVelY = (instVelY * 0.5) + (_throwVelY * 0.5);

                    currentRotation += _throwVelX * 0.5;
                    DragRotation.Angle = currentRotation;
                }
            }

            _lastMouseScreenPos = currentMousePos;
        }

        private void HandleDragDropNormal()
        {
            _isDragging = false;

            ChangeState(PetState.Idle);
            UpdateFrame();

            DoubleAnimation springAnim = new DoubleAnimation
            {
                To = 0,
                Duration = TimeSpan.FromMilliseconds(1000),
                EasingFunction = new ElasticEase { Oscillations = 4, Springiness = 4, EasingMode = EasingMode.EaseOut }
            };
            DragRotation.BeginAnimation(RotateTransform.AngleProperty, springAnim);
        }

        private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isMouseDown)
            {
                _isMouseDown = false;
                this.ReleaseMouseCapture();

                if (_isDragging)
                {
                    _isDragging = false;
                    if (isSmol)
                    {
                        double throwMultiplier = ApplySmolPhysicsProfile();
                        velX = _throwVelX * throwMultiplier * smolSpeed;
                        velY = _throwVelY * throwMultiplier * smolSpeed;
                        StartSmolBoostWindow();

                        ChangeState(PetState.Idle);
                    }
                    else
                    {
                        HandleDragDropNormal();
                    }
                }
            }
        }

        // Đã dọn dẹp khối tranh chấp Drag ở đây để tránh xung đột làm đơ góc lắc lư
        private void PhysicsTimer_Tick(object? sender, EventArgs e)
        {
            if (_isDragging)
            {
                _lastWinX = this.Left;
                _lastWinY = this.Top;
                return;
            }

            if (isSmol)
            {
                velY += 0.12 * smolAcceleration;
                velX *= friction;
                velY *= friction;
                this.Left += velX;
                this.Top += velY;

                if (Math.Abs(velX) > 0.1 || Math.Abs(velY) > 0.1)
                {
                    currentRotation += velX * 3;
                    DragRotation.Angle = currentRotation;
                }

                var wa = SystemParameters.WorkArea;
                bool hit = false;

                if (this.Top < wa.Top) { this.Top = wa.Top; velY *= bounce; hit = true; }
                else if (this.Top + this.Height > wa.Bottom) { this.Top = wa.Bottom - this.Height; velY *= bounce; hit = true; }
                if (this.Left < wa.Left) { this.Left = wa.Left; velX *= bounce; hit = true; }
                else if (this.Left + this.Width > wa.Right) { this.Left = wa.Right - this.Width; velX *= bounce; hit = true; }

                ApplySmolMomentum(hit);

                if (hit && (Math.Abs(velX) + Math.Abs(velY) > 5) && rand.Next(10) < 3)
                {
                    string[] cries = { "Á!", "Ui da!", "Đau tớ!", "Cứu!" };
                    new SpeechBubble(cries[rand.Next(cries.Length)], this, 1000).Show();
                }
            }

            _lastWinX = this.Left;
            _lastWinY = this.Top;
        }

        private void Window_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (isSmol) { ToggleSmolMode(); return; }
            if (isFocusMode) return;
            if (e.ChangedButton == MouseButton.Left)
            {
                ChangeState(PetState.Happy);

                if (isBigChatOpen)
                {
                    if (bigChatWindow != null && bigChatWindow.IsLoaded) { bigChatWindow.Activate(); return; }
                    else { isBigChatOpen = false; bigChatWindow = null; }
                }

                if (chatWindow == null || !chatWindow.IsLoaded)
                {
                    chatWindow = new ChatInputWindow(this);
                    chatWindow.Closed += (s, args) => chatWindow = null;
                    chatWindow.Show();
                }
                else { chatWindow.Close(); chatWindow = null; }
            }
        }

        public void OpenExclusiveWindow(Window newWin)
        {
            if (isFocusMode) return;

            var wa = SystemParameters.WorkArea;
            newWin.WindowStartupLocation = WindowStartupLocation.Manual;

            if (currentExclusiveWindow == newWin && newWin.IsVisible)
            {
                newWin.Activate();
                return;
            }

            if (currentExclusiveWindow != null && currentExclusiveWindow.IsVisible)
            {
                Window oldWin = currentExclusiveWindow;
                AnimateWindowToAstra(oldWin, () =>
                {
                    HideOrCloseExclusiveWindow(oldWin);
                });

                var overlapTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(95) };
                overlapTimer.Tick += (_, _) =>
                {
                    overlapTimer.Stop();
                    ShowNewWindow(newWin, wa);
                };
                overlapTimer.Start();
            }
            else ShowNewWindow(newWin, wa);
        }

        private void ShowNewWindow(Window newWin, Rect wa)
        {
            currentExclusiveWindow = newWin;
            StopWindowAnimations(newWin);

            double targetLeft = wa.Left + (wa.Width - GetWindowVisualWidth(newWin)) / 2;
            double targetTop = wa.Top + (wa.Height - GetWindowVisualHeight(newWin)) / 2;
            System.Windows.Point start = GetAstraWindowOrigin(newWin);

            newWin.Left = start.X;
            newWin.Top = start.Y;
            newWin.Opacity = 0;
            ScaleTransform? contentScale = PrepareWindowContentScale(newWin, 0.62);
            newWin.Show();
            newWin.UpdateLayout();

            targetLeft = wa.Left + (wa.Width - GetWindowVisualWidth(newWin)) / 2;
            targetTop = wa.Top + (wa.Height - GetWindowVisualHeight(newWin)) / 2;

            var easing = new BackEase { Amplitude = 0.24, EasingMode = EasingMode.EaseOut };
            var driftEase = new CubicEase { EasingMode = EasingMode.EaseOut };
            DoubleAnimation flyX = new DoubleAnimation
            {
                To = targetLeft,
                Duration = TimeSpan.FromMilliseconds(390),
                EasingFunction = driftEase
            };
            DoubleAnimation flyY = new DoubleAnimation
            {
                To = targetTop,
                Duration = TimeSpan.FromMilliseconds(430),
                EasingFunction = easing
            };
            DoubleAnimation fadeIn = new DoubleAnimation(1, TimeSpan.FromMilliseconds(260))
            {
                BeginTime = TimeSpan.FromMilliseconds(20)
            };
            DoubleAnimation scaleIn = new DoubleAnimation(1, TimeSpan.FromMilliseconds(420)) { EasingFunction = easing };
            newWin.BeginAnimation(Window.LeftProperty, flyX);
            newWin.BeginAnimation(Window.TopProperty, flyY);
            newWin.BeginAnimation(Window.OpacityProperty, fadeIn);
            if (contentScale != null)
            {
                contentScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleIn);
                contentScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleIn);
            }
        }

        private static ScaleTransform? PrepareWindowContentScale(Window window, double initialScale)
        {
            if (window.Content is not FrameworkElement content)
                return null;

            content.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
            var scale = new ScaleTransform(initialScale, initialScale);
            content.RenderTransform = scale;
            return scale;
        }

        public void CloseExclusiveWindow()
        {
            if (currentExclusiveWindow != null && currentExclusiveWindow.IsVisible)
            {
                Window oldWin = currentExclusiveWindow;
                AnimateWindowToAstra(oldWin, () =>
                {
                    HideOrCloseExclusiveWindow(oldWin);
                    if (currentExclusiveWindow == oldWin) currentExclusiveWindow = null;
                });
            }
        }

        private void AnimateWindowToAstra(Window window, Action completed)
        {
            StopWindowAnimations(window);

            System.Windows.Point target = GetAstraWindowOrigin(window);
            ScaleTransform? contentScale = PrepareWindowContentScale(window, 1);
            var easing = new CubicEase { EasingMode = EasingMode.EaseIn };

            DoubleAnimation flyX = new DoubleAnimation(target.X, TimeSpan.FromMilliseconds(300))
            {
                EasingFunction = easing
            };
            DoubleAnimation flyY = new DoubleAnimation(target.Y, TimeSpan.FromMilliseconds(320))
            {
                EasingFunction = easing
            };
            DoubleAnimation fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(240))
            {
                BeginTime = TimeSpan.FromMilliseconds(45),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };
            DoubleAnimation scaleOut = new DoubleAnimation(0.62, TimeSpan.FromMilliseconds(300))
            {
                EasingFunction = easing
            };

            flyY.Completed += (s, e) => completed();
            window.BeginAnimation(Window.LeftProperty, flyX);
            window.BeginAnimation(Window.TopProperty, flyY);
            window.BeginAnimation(Window.OpacityProperty, fade);

            if (contentScale != null)
            {
                contentScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleOut);
                contentScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleOut);
            }
        }

        private void HideOrCloseExclusiveWindow(Window window)
        {
            StopWindowAnimations(window);

            if (window is DashboardWindow dashboardWindow)
            {
                if (dashboard == dashboardWindow)
                    dashboard = null;

                dashboardWindow.Close();
            }
            else if (window is SettingsWindow || window is PomodoroSetupWindow || window is ChatHistoryWindow || window is WardrobeWindow)
                window.Close();
            else
                window.Hide();

            QueueMemoryTrim();
        }

        private void StopWindowAnimations(Window window)
        {
            window.BeginAnimation(Window.LeftProperty, null);
            window.BeginAnimation(Window.TopProperty, null);
            window.BeginAnimation(Window.OpacityProperty, null);

            if (window.Content is FrameworkElement content && content.RenderTransform is ScaleTransform scale)
            {
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            }
        }

        private System.Windows.Point GetAstraWindowOrigin(Window window)
        {
            double windowWidth = GetWindowVisualWidth(window);
            double windowHeight = GetWindowVisualHeight(window);
            return new System.Windows.Point(
                Left + (ActualWidth > 0 ? ActualWidth : Width) / 2 - windowWidth / 2,
                Top + (ActualHeight > 0 ? ActualHeight : Height) / 2 - windowHeight / 2);
        }

        private static double GetWindowVisualWidth(Window window)
        {
            if (window.ActualWidth > 0) return window.ActualWidth;
            if (!double.IsNaN(window.Width) && window.Width > 0) return window.Width;
            return 520;
        }

        private static double GetWindowVisualHeight(Window window)
        {
            if (window.ActualHeight > 0) return window.ActualHeight;
            if (!double.IsNaN(window.Height) && window.Height > 0) return window.Height;
            return 420;
        }

        private static void QueueMemoryTrim()
        {
            MemoryOptimizer.TrimSoon();
        }

        public void ToggleSmolMode()
        {
            if (_isSmolTransitioning) return;
            var container = PetImage.Parent as FrameworkElement;

            if (!isSmol)
            {
                _isSmolTransitioning = true;
                originalWidth = this.Width; originalHeight = this.Height;
                double targetSize = smolSize;

                var easing = new BackEase { Amplitude = 0.28, EasingMode = EasingMode.EaseInOut };
                DoubleAnimation shrinkWidth = new DoubleAnimation(targetSize, TimeSpan.FromMilliseconds(460)) { EasingFunction = easing };
                DoubleAnimation shrinkHeight = new DoubleAnimation(targetSize, TimeSpan.FromMilliseconds(460)) { EasingFunction = easing };
                DoubleAnimation spin = new DoubleAnimation(DragRotation.Angle + 360, TimeSpan.FromMilliseconds(520))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
                };

                shrinkHeight.Completed += (s, e) =>
                {
                    this.BeginAnimation(Window.WidthProperty, null);
                    this.BeginAnimation(Window.HeightProperty, null);
                    DragRotation.BeginAnimation(RotateTransform.AngleProperty, null);

                    isSmol = true;
                    this.Width = targetSize;
                    this.Height = targetSize;

                    if (container != null)
                        container.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);

                    PetImage.Width = targetSize * 0.75;
                    PetImage.Height = targetSize * 0.75;

                    string path = Path.Combine(AppContext.BaseDirectory, "assets", "rolling", "rolling.png");
                    var rollingImage = File.Exists(path) ? LoadFrozenBitmap(path, (int)Math.Ceiling(targetSize)) : null;
                    if (rollingImage != null) PetImage.Source = rollingImage;

                    ApplySmolPhysicsProfile();

                    velY = 0;
                    velX = (rand.NextDouble() - 0.5) * 15 * smolSpeed;
                    StartSmolBoostWindow();
                    currentRotation = DragRotation.Angle;
                    _isSmolTransitioning = false;
                };

                this.BeginAnimation(Window.WidthProperty, shrinkWidth);
                this.BeginAnimation(Window.HeightProperty, shrinkHeight);
                DragRotation.BeginAnimation(RotateTransform.AngleProperty, spin);
            }
            else
            {
                _isSmolTransitioning = true;
                isSmol = false;
                double targetWidth = originalWidth > 0 ? originalWidth : 300;
                double targetHeight = originalHeight > 0 ? originalHeight : 300;

                if (container != null)
                    container.RenderTransformOrigin = new System.Windows.Point(0.5, 0.1);

                var easing = new ElasticEase { Oscillations = 1, Springiness = 7, EasingMode = EasingMode.EaseOut };
                DoubleAnimation growWidth = new DoubleAnimation(targetWidth, TimeSpan.FromMilliseconds(520)) { EasingFunction = easing };
                DoubleAnimation growHeight = new DoubleAnimation(targetHeight, TimeSpan.FromMilliseconds(520)) { EasingFunction = easing };
                DoubleAnimation unwind = new DoubleAnimation(0, TimeSpan.FromMilliseconds(360))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };

                growHeight.Completed += (s, e) =>
                {
                    this.BeginAnimation(Window.WidthProperty, null);
                    this.BeginAnimation(Window.HeightProperty, null);
                    DragRotation.BeginAnimation(RotateTransform.AngleProperty, null);
                    this.Width = targetWidth;
                    this.Height = targetHeight;

                    PetImage.Width = double.NaN;
                    PetImage.Height = double.NaN;

                    ChangeState(PetState.Idle);
                    UpdateFrame();
                    DragRotation.Angle = 0;
                    currentRotation = 0;
                    _isSmolTransitioning = false;
                };

                this.BeginAnimation(Window.WidthProperty, growWidth);
                this.BeginAnimation(Window.HeightProperty, growHeight);
                DragRotation.BeginAnimation(RotateTransform.AngleProperty, unwind);
            }
        }

        private double ApplySmolPhysicsProfile()
        {
            int mode = Math.Clamp(DataManager.Data.SmolConfig.PhysicsMode, 0, 2);

            if (mode == 1)
            {
                friction = 0.99;
                bounce = -0.95;
                return 1.5;
            }

            if (mode == 2)
            {
                friction = 0.85;
                bounce = -0.4;
                return 0.8;
            }

            friction = 0.94;
            bounce = -0.7;
            return 1.2;
        }

        private void StartSmolBoostWindow()
        {
            smolBoostEndsAtUtc = smolMomentumBoost > 0 && smolBoostDurationSeconds > 0
                ? DateTime.UtcNow.AddSeconds(smolBoostDurationSeconds)
                : DateTime.MinValue;
        }

        private void ApplySmolMomentum(bool hitWall)
        {
            if (smolMomentumBoost <= 0) return;

            double speed = Math.Sqrt((velX * velX) + (velY * velY));
            if (speed < 0.08) return;

            if (DateTime.UtcNow <= smolBoostEndsAtUtc)
            {
                double cruiseBoost = 1 + (smolMomentumBoost * 0.035);
                double wallBoost = hitWall ? 1 + (smolMomentumBoost * 0.12) : 1;
                LimitSmolVelocity(speed * cruiseBoost * wallBoost);
                return;
            }

            double energyLoss = Math.Clamp(0.985 - (smolMomentumBoost * 0.018), 0.92, 0.985);
            velX *= energyLoss;
            velY *= energyLoss;
        }

        private void LimitSmolVelocity(double requestedSpeed)
        {
            double currentSpeed = Math.Sqrt((velX * velX) + (velY * velY));
            if (currentSpeed < 0.08) return;

            double maxSpeed = 12 + (smolSpeed * 10) + (smolMomentumBoost * 16);
            double targetSpeed = Math.Clamp(requestedSpeed, 0, maxSpeed);
            double multiplier = targetSpeed / currentSpeed;
            velX *= multiplier;
            velY *= multiplier;
        }

        public void OpenDashboard() { if (isFocusMode) return; DataManager.TrackDashboardOpen(); if (dashboard == null || !dashboard.IsLoaded) { dashboard = new DashboardWindow(); } OpenExclusiveWindow(dashboard); }
        public void CloseAllChats() { chatWindow?.Close(); chatWindow = null; bigChatWindow?.Close(); bigChatWindow = null; isBigChatOpen = false; }
        private void MenuSmol_Click(object sender, RoutedEventArgs e) => ToggleSmolMode();

        private void MenuWardrobe_Click(object sender, RoutedEventArgs e)
        {
            if (!isFocusMode) OpenExclusiveWindow(new WardrobeWindow(this));
        }

        private void MenuBigChat_Click(object sender, RoutedEventArgs e)
        {
            OpenBigChatFromMenu();
        }
        private void MenuDashboard_Click(object sender, RoutedEventArgs e) => OpenDashboard();
        private void MenuPomodoro_Click(object sender, RoutedEventArgs e) { if (!isFocusMode) OpenExclusiveWindow(new PomodoroSetupWindow(this)); }
        private void MenuSettings_Click(object sender, RoutedEventArgs e) { if (!isFocusMode) OpenExclusiveWindow(new SettingsWindow()); }
        private void MenuExit_Click(object sender, RoutedEventArgs e) => Close();

        private void OpenBigChatFromMenu()
        {
            if (isFocusMode || isBigChatOpen) return;

            isBigChatOpen = true;
            bigChatWindow = new ChatHistoryWindow(this);
            bigChatWindow.Closed += (s, args) => { isBigChatOpen = false; bigChatWindow = null; ChangeState(PetState.Idle); };
            OpenExclusiveWindow(bigChatWindow);
        }

        private void TaskRadarTimer_Tick(object? sender, EventArgs e)
        {
            string currentMinute = DateTime.Now.ToString("HH:mm");
            if (currentMinute == lastTriggeredMinute) return;
            string todayKey = DateTime.Today.ToString("yyyy-MM-dd");
            if (DataManager.Data.Tasks.TryGetValue(todayKey, out string? todayTasks))
            {
                string[] lines = todayTasks.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < lines.Length; i++)
                {
                    string trimmed = lines[i].Trim();
                    if (trimmed.StartsWith("[") && trimmed.Length >= 7 && trimmed[6] == ']')
                    {
                        if (trimmed.Substring(1, 5) == currentMinute)
                        {
                            TriggerReminder(trimmed.Substring(7).Trim(), todayKey, i, lines);
                            lastTriggeredMinute = currentMinute;
                            return;
                        }
                    }
                }
            }
        }

        public void TriggerReminder(string task, string dateKey, int lineIndex, string[] allLines)
        {
            bool isHandled = false;

            StartReminderStorm($"⚠️ {task}\nĐÃ BẢO LÀ LÀM NGAY ĐI CƠ MÀ!!!");

            var notif = new AstraNotificationWindow(
                title: "⏰ Tới giờ làm việc!",
                message: $"Nhiệm vụ: {task}\nBấm vào đây để tắt báo động!",
                btn1Text: "✅ Làm ngay",
                action1: () => { isHandled = true; StopReminderStorm(); },
                btn2Text: "⏳ Lùi 5 phút",
                action2: () => {
                    isHandled = true; StopReminderStorm();
                    DateTime newTime = DateTime.Now.AddMinutes(5);
                    allLines[lineIndex] = $"[{newTime:HH:mm}] {task}";
                    DataManager.Data.Tasks[dateKey] = string.Join(Environment.NewLine, allLines);
                    DataManager.SaveData();
                }
            );

            notif.Closed += (s, e) => {
                if (!isHandled) TriggerReminder(task, dateKey, lineIndex, allLines);
            };
            notif.Show();
        }

        private void StartReminderStorm(string text)
        {
            if (spamTimer != null && spamTimer.IsEnabled) return;
            spamTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            spamTimer.Tick += (s, e) =>
            {
                if (activePopups.Count >= 50) { activePopups[0].Close(); activePopups.RemoveAt(0); }
                var popup = new ReminderPopup(text);
                popup.Show();
                activePopups.Add(popup);
            };
            spamTimer.Start();
        }

        private void StopReminderStorm()
        {
            spamTimer?.Stop();
            foreach (var popup in activePopups) popup.Close();
            activePopups.Clear();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            HideMainPetFromTaskView();
            _windowHandle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            _source = System.Windows.Interop.HwndSource.FromHwnd(_windowHandle);
            _source.AddHook(HwndHook);

            RegisterHotKey(_windowHandle, HOTKEY_ID, MOD_CONTROL, VK_SPACE);
        }

        private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_HOTKEY = 0x0312;
            if (msg == WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
            {
                if (!isFocusMode)
                {
                    if (chatWindow == null || !chatWindow.IsLoaded)
                    {
                        chatWindow = new ChatInputWindow(this);
                        chatWindow.Closed += (s, args) => chatWindow = null;
                        chatWindow.Show();
                    }
                    else
                    {
                        chatWindow.Activate();
                        if (chatWindow.WindowState == WindowState.Minimized) chatWindow.WindowState = WindowState.Normal;
                    }
                }
                handled = true;
            }
            return IntPtr.Zero;
        }

        protected override void OnClosed(EventArgs e)
        {
            if (_source != null)
            {
                _source.RemoveHook(HwndHook);
                _source = null;
            }
            UnregisterHotKey(_windowHandle, HOTKEY_ID);
            base.OnClosed(e);
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (!forceClose)
            {
                e.Cancel = true;
                var existingExitWin = System.Windows.Application.Current.Windows.OfType<ExitConfirmWindow>().FirstOrDefault();
                if (existingExitWin != null) { existingExitWin.Activate(); return; }
                new ExitConfirmWindow(this).Show();
            }
            else
            {
                randomThoughtTimer?.Stop();
                taskRadarTimer?.Stop();
                animTimer?.Stop();
                topmostTimer?.Stop();
                physicsTimer?.Stop();
                spamTimer?.Stop();
                StopReminderStorm();
                if (trayIcon != null) { trayIcon.Visible = false; trayIcon.Dispose(); }
            }
        }
    }
}
