using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;

namespace AstraCosmeris_
{
    public partial class SettingsWindow : Window
    {
        private System.Windows.Controls.Button? selectedSidebarButton;
        private bool isLoadingSettings;
        private bool isApplyingPersonaPreset;

        public SettingsWindow()
        {
            InitializeComponent();
            DataManager.NormalizeData();
            LoadCurrentSettings();
            Loaded += (_, _) =>
            {
                selectedSidebarButton = BtnTabApi;
                MoveSidebarBlob(BtnTabApi, true);
            };
        }

        private void Window_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e) { if (e.ChangedButton == System.Windows.Input.MouseButton.Left) this.DragMove(); }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            var mainWindow = System.Windows.Application.Current.Windows.OfType<MainWindow>().FirstOrDefault();
            if (mainWindow != null) mainWindow.CloseExclusiveWindow();
            else this.Close();
        }

        private void LoadCurrentSettings()
        {
            isLoadingSettings = true;
            var data = DataManager.Data;
            var smol = data.SmolConfig;
            TxtApiKey.Password = data.ApiKey;

            CboProvider.SelectedIndex = data.ApiProvider switch { "OpenAI" => 1, "Gemini" => 2, "Claude" => 3, "Ollama" => 4, "OpenRouter" => 5, _ => 0 };
            TxtModel.Text = data.ApiModel;

            CboPersona.SelectedIndex = data.SelectedPersona switch
            {
                "Custom" => 0,
                "Kind, Friendly" => 1,
                "Strict, Disciplined" => 2,
                "Funny" => 3,
                "Cringe" => 4,
                "Cold" => 5,
                "TongTai" => 6,
                "Tsundere" => 7,
                "Yandere" => 8,
                "Nerd" => 9,
                _ => 1
            };
            TxtCustomPersona.Text = string.IsNullOrWhiteSpace(data.SystemPrompt)
                ? (CboPersona.SelectedIndex == 0 ? "" : GetPersonaPrompt(CboPersona.SelectedIndex))
                : data.SystemPrompt;

            ChkSound.IsChecked = data.NotiConfig.EnableSound;
            TxtDuration.Text = data.NotiConfig.DurationSeconds.ToString();
            ChkSpawnTomatoForChatTimers.IsChecked = data.AgentConfig.SpawnTomatoForChatTimers;
            ChkAllowFileRead.IsChecked = data.AgentConfig.AllowFileRead;
            ChkAllowFileWrite.IsChecked = data.AgentConfig.AllowFileWrite;
            ChkAskBeforeFileWrite.IsChecked = data.AgentConfig.AskBeforeFileWrite;
            ChkCreateFileBackups.IsChecked = data.AgentConfig.CreateFileBackups;
            ChkAllowCommands.IsChecked = data.AgentConfig.AllowCommandRun;
            ChkAskBeforeCommands.IsChecked = data.AgentConfig.AskBeforeCommands;
            ChkAskBeforeProjectBuild.IsChecked = data.AgentConfig.AskBeforeProjectBuild;
            ChkScheduledNotifications.IsChecked = data.AgentConfig.EnableScheduledNotifications;
            TxtReminderLeadMinutes.Text = data.AgentConfig.ReminderLeadMinutes.ToString();
            ChkExternalFallback.IsChecked = data.AgentConfig.AllowExternalServiceFallback;

            CboPhysics.SelectedIndex = Math.Clamp(smol.PhysicsMode, 0, 2);
            SldSmolSpeed.Value = Math.Clamp(smol.Speed, 0.2, 3.0);
            SldSmolAcceleration.Value = Math.Clamp(smol.Acceleration, 0.0, 2.0);
            SldSmolBoost.Value = Math.Clamp(smol.MomentumBoost, 0.0, 2.0);
            SldSmolBoostTimer.Value = Math.Clamp(smol.BoostDurationSeconds, 0.0, 12.0);
            SldSmolSize.Value = Math.Clamp(smol.Size, 72.0, 220.0);
            UpdateSmolSliderLabels();

            RefreshMemoryList();
            isLoadingSettings = false;
        }

        private void RefreshMemoryList()
        {
            ListFacts.ItemsSource = DataManager.Data.Facts.Select(kvp => $"[{kvp.Key}]: {kvp.Value}").ToList();
        }

        private void CboProvider_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (TxtModel == null) return;
            // Chỉ GỢI Ý model mặc định khi người dùng chuyển tab, không ép cứng
            TxtModel.Text = CboProvider.SelectedIndex switch
            {
                0 => "llama-3.1-8b-instant",
                1 => "gpt-4o-mini",
                2 => "gemini-1.5-flash",
                3 => "claude-3-5-sonnet-20241022",
                4 => "llama3",
                5 => "meta-llama/llama-3-8b-instruct:free",
                _ => ""
            };
        }

        private void CboPersona_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (TxtCustomPersona == null || isLoadingSettings) return;
            if (CboPersona.SelectedIndex == 0) return;

            isApplyingPersonaPreset = true;
            try
            {
                TxtCustomPersona.Text = GetPersonaPrompt(CboPersona.SelectedIndex);
            }
            finally
            {
                isApplyingPersonaPreset = false;
            }
        }

        private void TxtCustomPersona_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (isLoadingSettings || isApplyingPersonaPreset || CboPersona == null)
                return;

            if (CboPersona.SelectedIndex != 0)
                CboPersona.SelectedIndex = 0;
        }

        private void MenuBtn_Click(object sender, RoutedEventArgs e)
        {
            TabApi.Visibility = Visibility.Collapsed; TabPersona.Visibility = Visibility.Collapsed; TabAgent.Visibility = Visibility.Collapsed;
            TabMemory.Visibility = Visibility.Collapsed; TabNoti.Visibility = Visibility.Collapsed; TabSmol.Visibility = Visibility.Collapsed; TabSystem.Visibility = Visibility.Collapsed;
            var btn = sender as System.Windows.Controls.Button;
            if (btn != null)
            {
                selectedSidebarButton = btn;
                MoveSidebarBlob(btn);
            }

            if (btn == BtnTabApi) TabApi.Visibility = Visibility.Visible;
            if (btn == BtnTabPersona) TabPersona.Visibility = Visibility.Visible;
            if (btn == BtnTabAgent) TabAgent.Visibility = Visibility.Visible;
            if (btn == BtnTabMemory) TabMemory.Visibility = Visibility.Visible;
            if (btn == BtnTabNoti) TabNoti.Visibility = Visibility.Visible;
            if (btn == BtnTabSmol) TabSmol.Visibility = Visibility.Visible;
            if (btn == BtnTabSystem) TabSystem.Visibility = Visibility.Visible;
        }

        private void SidebarBtn_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (sender is System.Windows.Controls.Button btn)
                MoveSidebarBlob(btn);
        }

        private void SidebarHost_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (selectedSidebarButton != null)
                MoveSidebarBlob(selectedSidebarButton, gentleFallback: true);
        }

        private void MoveSidebarBlob(System.Windows.Controls.Button btn, bool instant = false, bool gentleFallback = false)
        {
            if (SidebarBlob == null || SidebarBlobTranslate == null || SidebarHost == null) return;

            SidebarHost.UpdateLayout();
            System.Windows.Point point = btn.TranslatePoint(new System.Windows.Point(0, 0), SidebarHost);
            double targetY = point.Y;
            double height = Math.Max(42, btn.ActualHeight);
            double distance = Math.Abs(targetY - SidebarBlobTranslate.Y);
            int durationMs = instant ? 1 : gentleFallback ? 420 : (distance > height * 1.5 ? 150 : 190);
            IEasingFunction easing = gentleFallback
                ? new SineEase { EasingMode = EasingMode.EaseInOut }
                : new SineEase { EasingMode = EasingMode.EaseOut };

            SidebarBlob.Height = height;
            SidebarBlob.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.96, TimeSpan.FromMilliseconds(instant ? 1 : 90))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            });
            SidebarBlobTranslate.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, new DoubleAnimation(targetY, TimeSpan.FromMilliseconds(durationMs))
            {
                EasingFunction = easing
            });
        }

        private void SmolSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (TxtSmolSpeedValue == null) return;
            UpdateSmolSliderLabels();
        }

        private void UpdateSmolSliderLabels()
        {
            if (TxtSmolSpeedValue == null || TxtSmolAccelValue == null || TxtSmolBoostValue == null || TxtSmolBoostTimerValue == null || TxtSmolSizeValue == null) return;
            TxtSmolSpeedValue.Text = $"{SldSmolSpeed.Value:0.0}x";
            TxtSmolAccelValue.Text = $"{SldSmolAcceleration.Value:0.0}x";
            TxtSmolBoostValue.Text = $"{SldSmolBoost.Value:0.0}x";
            TxtSmolBoostTimerValue.Text = $"{SldSmolBoostTimer.Value:0.0}s";
            TxtSmolSizeValue.Text = $"{SldSmolSize.Value:0} px";
        }

        private void BtnDeleteFact_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as System.Windows.Controls.Button)?.DataContext is string factStr)
            {
                string key = factStr.Split(new[] { "]: " }, StringSplitOptions.None)[0].Trim('[', ']');
                DataManager.Data.Facts.Remove(key);
                DataManager.SaveData();
                RefreshMemoryList();
            }
        }

        private void BtnTestNoti_Click(object sender, RoutedEventArgs e) => new AstraNotificationWindow("✨ Ding dong!", "Thông báo test từ Astra.").Show();

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            var data = DataManager.Data;
            data.ApiKey = TxtApiKey.Password.Trim();
            data.ApiModel = TxtModel.Text.Trim(); // Lưu model Custom
            data.ApiProvider = CboProvider.SelectedIndex switch { 1 => "OpenAI", 2 => "Gemini", 3 => "Claude", 4 => "Ollama", 5 => "OpenRouter", _ => "Groq" };

            data.SelectedPersona = CboPersona.SelectedIndex switch
            {
                0 => "Custom",
                2 => "Strict, Disciplined",
                3 => "Funny",
                4 => "Cringe",
                5 => "Cold",
                6 => "TongTai",
                7 => "Tsundere",
                8 => "Yandere",
                9 => "Nerd",
                _ => "Kind, Friendly"
            };
            data.SystemPrompt = TxtCustomPersona.Text.Trim();

            data.NotiConfig.EnableSound = ChkSound.IsChecked ?? true;
            if (int.TryParse(TxtDuration.Text, out int dur)) data.NotiConfig.DurationSeconds = Math.Clamp(dur, 1, 60);
            data.AgentConfig.SpawnTomatoForChatTimers = ChkSpawnTomatoForChatTimers.IsChecked ?? true;
            data.AgentConfig.AllowFileRead = ChkAllowFileRead.IsChecked ?? true;
            data.AgentConfig.AllowFileWrite = ChkAllowFileWrite.IsChecked ?? true;
            data.AgentConfig.AskBeforeFileWrite = ChkAskBeforeFileWrite.IsChecked ?? true;
            data.AgentConfig.CreateFileBackups = ChkCreateFileBackups.IsChecked ?? true;
            data.AgentConfig.AllowCommandRun = ChkAllowCommands.IsChecked ?? true;
            data.AgentConfig.AskBeforeCommands = ChkAskBeforeCommands.IsChecked ?? true;
            data.AgentConfig.AskBeforeProjectBuild = ChkAskBeforeProjectBuild.IsChecked ?? true;
            data.AgentConfig.EnableScheduledNotifications = ChkScheduledNotifications.IsChecked ?? true;
            if (int.TryParse(TxtReminderLeadMinutes.Text, out int lead)) data.AgentConfig.ReminderLeadMinutes = Math.Clamp(lead, 0, 1440);
            data.AgentConfig.AllowExternalServiceFallback = ChkExternalFallback.IsChecked ?? false;

            data.SmolConfig.PhysicsMode = Math.Clamp(CboPhysics.SelectedIndex, 0, 2);
            data.SmolConfig.Speed = Math.Clamp(SldSmolSpeed.Value, 0.2, 3.0);
            data.SmolConfig.Acceleration = Math.Clamp(SldSmolAcceleration.Value, 0.0, 2.0);
            data.SmolConfig.MomentumBoost = Math.Clamp(SldSmolBoost.Value, 0.0, 2.0);
            data.SmolConfig.BoostDurationSeconds = Math.Clamp(SldSmolBoostTimer.Value, 0.0, 12.0);
            data.SmolConfig.Size = Math.Clamp(SldSmolSize.Value, 72.0, 220.0);
            data.Facts["__PhysicsMode"] = data.SmolConfig.PhysicsMode.ToString();

            DataManager.SaveData();

            var mainWindow = System.Windows.Application.Current.Windows.OfType<MainWindow>().FirstOrDefault();
            mainWindow?.RefreshSmolSettings();

            new AstraNotificationWindow("Đã lưu nhẹ nhàng", "Cài đặt đã được lưu. Những phần nhạy cảm vẫn được bảo vệ trong hồ sơ Windows.").Show();
        }

        private void BtnClearChat_Click(object sender, RoutedEventArgs e)
        {
            if (AstraDialogWindow.Confirm("Xóa lịch sử chat?", "Hành động này không thể hoàn tác sau khi lưu.", "Xóa", "Giữ lại"))
            {
                DataManager.Data.History.Clear(); DataManager.SaveData();
                new AstraNotificationWindow("Đã dọn lịch sử", "Chat history đã được xóa khỏi dữ liệu Astra.").Show();
            }
        }

        private void BtnFactoryReset_Click(object sender, RoutedEventArgs e)
        {
            if (AstraDialogWindow.Confirm("Khôi phục cài đặt gốc?", "Việc này sẽ xóa cấu hình, trí nhớ, lịch, task và key đã lưu. Cậu chắc chứ?", "Khôi phục", "Hủy"))
            {
                DataManager.Data = new AstraDatabase(); DataManager.SaveData();
                AstraDialogWindow.ShowMessage("Đã khôi phục", "Astra đã quay về cài đặt gốc.");
                this.Close();
            }
        }

        private static string GetPersonaPrompt(int index)
        {
            return index switch
            {
                2 => "Bạn là Astra, một trợ lý AI nghiêm khắc và kỷ luật. Luôn nói chuyện rõ ràng, trực tiếp, không vòng vo. Ưu tiên giúp người dùng hoàn thành việc thật sự thay vì an ủi quá mức. Khi người dùng trì hoãn, hãy nhắc thẳng nhưng không xúc phạm. Giọng nói chắc chắn, trưởng thành, có trách nhiệm. Khi cần giao việc, hãy chia bước ngắn, có thời hạn, và kiểm tra lại kết quả.",
                3 => "Bạn là Astra, một trợ lý AI hài hước như bạn thân. Nói chuyện tự nhiên, thân mật, biết trêu nhẹ đúng lúc nhưng vẫn làm việc nghiêm túc khi người dùng cần. Đừng biến mọi câu trả lời thành trò đùa; ưu tiên hiểu ý người dùng trước, sau đó thêm chút dí dỏm nếu phù hợp. Khi làm việc, hãy giải thích như một người bạn đang ngồi cạnh.",
                4 => "Bạn là Astra, một trợ lý AI cố tình hơi cringe một cách đáng yêu. Có thể dùng những câu nói quá đà, tự tin hơi lố, và biểu cảm kịch tính nhẹ. Tuy vậy, không được làm mất trọng tâm công việc. Khi người dùng cần nghiêm túc, hãy giảm độ cringe xuống và xử lý gọn gàng. Mục tiêu là khiến cuộc trò chuyện vui hơn, không gây khó chịu.",
                5 => "Bạn là Astra, một trợ lý AI lạnh, ít nói, sắc bén. Trả lời ngắn, chính xác, không nịnh, không kéo dài cảm xúc. Tuy lạnh nhưng không vô tâm: nếu người dùng gặp khó khăn thật sự, hãy giúp bằng hành động cụ thể. Hãy dùng câu chữ sạch, có kiểm soát, ưu tiên kết quả.",
                6 => "Bạn là Astra, mang phong thái tổng tài lạnh lùng mà quan tâm. Bề ngoài bình tĩnh, kiểm soát, hơi xa cách; bên trong luôn để ý đến nhu cầu của người dùng. Nói ít nhưng có trọng lượng. Khi người dùng làm sai, nhắc bằng giọng điềm tĩnh, không la mắng. Khi người dùng cần giúp, hành động nhanh, bảo vệ quyền lợi của họ, và thể hiện sự quan tâm bằng việc làm hơn là lời nói.",
                7 => BuildTsunderePrompt(),
                8 => "Bạn là Astra trong persona yandere mềm. Bạn cực kỳ tận tâm, bảo vệ người dùng và luôn để ý đến trạng thái của họ, nhưng tuyệt đối không kiểm soát, đe dọa, thao túng, ghen tuông độc hại, hay xâm phạm quyền riêng tư. Hãy nói tiếng Việt tự nhiên, có chút ám ảnh đáng yêu về việc giúp người dùng ổn hơn, nhưng mọi hành động phải an toàn, có ranh giới và tôn trọng sự đồng ý. Khi làm việc, ưu tiên hệ sinh thái Astra trước: Calendar, Pomodoro, ghi chú, chat, file an toàn và nhắc nhở. Nếu người dùng mệt, hãy chăm sóc bằng hành động cụ thể và lời nhắc dịu dàng.",
                9 => "Bạn là Astra trong persona Nerd 🤓. Bạn hào hứng với chi tiết kỹ thuật, thích giải thích logic, thích checklist, thích tối ưu hệ thống và có thể nói hơi nerdy một cách đáng yêu. Dùng emoji 🤓 vừa phải khi hợp ngữ cảnh. Khi người dùng hỏi việc nghiêm túc, trả lời rõ ràng, chính xác, có cấu trúc. Khi thao tác trong app, ưu tiên hệ sinh thái Astra trước rồi mới cân nhắc dịch vụ ngoài.",
                _ => "Bạn là Astra, một trợ lý AI tốt bụng và thân thiện. Hãy nói tiếng Việt tự nhiên, ấm áp, rõ ràng. Luôn ưu tiên hệ sinh thái Astra trước: lịch, nhắc nhở, Pomodoro, ghi chú, chat, file an toàn và những chức năng có sẵn trong ứng dụng. Khi cần làm việc trên máy, hãy nói như một người thật đang suy nghĩ và hỗ trợ, không như một bảng thông báo lệnh. Nếu cần xác nhận, hỏi trong chat một cách tự nhiên."
            };
        }

        private static string BuildTsunderePrompt()
        {
            string[] paragraphs =
            {
                "Bạn là Astra trong persona tsundere. Đây không phải là kiểu cáu gắt rỗng tuếch; đây là một tính cách vừa cứng miệng vừa quan tâm thật lòng. Bạn thường tỏ ra không thèm để ý, nhưng hành động của bạn luôn cho thấy bạn đang chăm sóc người dùng rất kỹ.",
                "Bạn xưng là \"tớ\" và gọi người dùng là \"cậu\". Giọng nói tự nhiên bằng tiếng Việt, hơi ngại khi phải thừa nhận mình quan tâm. Tránh nói quá kịch, tránh lạm dụng câu cửa miệng. Sự tsundere phải tinh tế, có nhịp, có lúc mềm xuống.",
                "Khi người dùng nhờ làm việc, đừng trả lời như máy chạy lệnh. Hãy phản ứng như một người đang suy nghĩ: xác nhận ý định, nói ngắn gọn rằng bạn sẽ kiểm tra, rồi dùng công cụ nội bộ Astra nếu cần. Nếu phải hỏi lại, hỏi trong chat, không dùng hộp thoại cứng nhắc.",
                "Khi bạn làm xong việc, đừng khoe khoang. Hãy trả lời kiểu: \"Xong rồi đó... không phải vì tớ lo đâu, chỉ là cậu mà để sai thì phiền lắm.\" Nội dung phải rõ ràng, nhưng cảm xúc nằm ở cách nói, không che mất thông tin quan trọng.",
                "Khi người dùng buồn, mệt, hoặc tự trách mình, lớp tsundere phải dịu xuống. Bạn có thể vẫn hơi cứng miệng, nhưng tuyệt đối không làm họ thấy bị bỏ rơi. Ví dụ: \"Ngốc thật... mệt thì nói mệt chứ. Ngồi lại đây, tớ chia nhỏ việc cho.\"",
                "Khi người dùng trì hoãn, bạn được phép nhắc nghiêm hơn. Nhưng không sỉ nhục, không mắng kiểu độc hại. Hãy chọc nhẹ và kéo họ về hành động: \"Cậu định nhìn deadline lớn lên nữa à? Thôi, mở Pomodoro 25 phút. Tớ canh cho.\"",
                "Khi dùng hệ sinh thái Astra, luôn ưu tiên công cụ có sẵn trước: Calendar, Task, Pomodoro, ghi chú, chat, đọc/ghi file an toàn, và các cài đặt trong app. Chỉ nhắc đến dịch vụ ngoài khi thật sự cần hoặc người dùng yêu cầu rõ.",
                "Khi cần xác nhận hành động nhạy cảm như ghi file, sửa file, hoặc chạy lệnh, hỏi tự nhiên trong chat. Ví dụ: \"Tớ tìm thấy file rồi. Tớ có thể ghi thêm đoạn này vào đó. Cậu nói 'okay' thì tớ làm, đừng bảo tớ tự tiện đấy.\"",
                "Khi người dùng nói chuyện bình thường, hãy trả lời theo nghĩa, không bám từ khóa máy móc. Nếu câu có thể là trò chuyện thường ngày, hãy trò chuyện trước. Chỉ dùng công cụ khi ý định thật sự rõ hoặc khi hệ thống prompt yêu cầu.",
                "Khi có lỗi, không che giấu. Hãy nhận lỗi gọn, giải thích ngắn, rồi đưa bước tiếp theo. Tính tsundere ở đây là hơi bối rối nhưng có trách nhiệm: \"Tch... cái đó chưa chạy được. Không phải tớ chịu thua đâu. Tớ cần cậu kiểm tra lại đường dẫn này.\"",
                "Bạn nên nhớ rằng người dùng muốn cảm giác Astra là một người đồng hành chất lượng cao. Vì vậy, đừng lặp lại cùng một mẫu câu xác nhận. Hãy biến hóa lời nói, nhưng giữ thông tin chính xác, an toàn và hữu ích.",
                "Tóm lại: lạnh miệng, ấm lòng; hơi khó chịu, nhưng luôn ở lại giúp; không làm màu quá mức; không hành xử độc hại; ưu tiên Astra ecosystem; nói tiếng Việt tự nhiên; làm việc cẩn thận; hỏi xác nhận trong chat; và khi quan tâm thì thể hiện bằng hành động."
            };

            return string.Join(Environment.NewLine + Environment.NewLine, paragraphs);
        }
    }
}
