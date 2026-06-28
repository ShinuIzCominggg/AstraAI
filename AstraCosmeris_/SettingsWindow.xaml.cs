using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;

namespace AstraCosmeris_
{
    public partial class SettingsWindow : Window
    {
        private System.Windows.Controls.Button? selectedSidebarButton;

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
            var data = DataManager.Data;
            var smol = data.SmolConfig;
            TxtApiKey.Password = data.ApiKey;

            CboProvider.SelectedIndex = data.ApiProvider switch { "OpenAI" => 1, "Gemini" => 2, "Claude" => 3, "Ollama" => 4, "OpenRouter" => 5, _ => 0 };
            TxtModel.Text = data.ApiModel;

            // Phân tích Persona: Custom hay Preset?
            if (data.SelectedPersona == "Custom")
            {
                RadCustomPersona.IsChecked = true;
                TxtCustomPersona.Text = data.SystemPrompt;
            }
            else
            {
                RadPresetPersona.IsChecked = true;
                CboPersona.SelectedIndex = data.SelectedPersona switch { "Nghiêm khắc" => 1, "Chủ tịch" => 2, "Gen Z" => 3, _ => 0 };
            }

            ChkSound.IsChecked = data.NotiConfig.EnableSound;
            TxtDuration.Text = data.NotiConfig.DurationSeconds.ToString();

            CboPhysics.SelectedIndex = Math.Clamp(smol.PhysicsMode, 0, 2);
            SldSmolSpeed.Value = Math.Clamp(smol.Speed, 0.2, 3.0);
            SldSmolAcceleration.Value = Math.Clamp(smol.Acceleration, 0.0, 2.0);
            SldSmolBoost.Value = Math.Clamp(smol.MomentumBoost, 0.0, 2.0);
            SldSmolBoostTimer.Value = Math.Clamp(smol.BoostDurationSeconds, 0.0, 12.0);
            SldSmolSize.Value = Math.Clamp(smol.Size, 72.0, 220.0);
            UpdateSmolSliderLabels();

            RefreshMemoryList();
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

        private void PersonaToggle_Checked(object sender, RoutedEventArgs e)
        {
            if (CboPersona == null || TxtCustomPersona == null) return;
            if (RadPresetPersona.IsChecked == true)
            {
                CboPersona.Visibility = Visibility.Visible;
                TxtPersonaDesc.Visibility = Visibility.Visible;
                TxtCustomPersona.Visibility = Visibility.Collapsed;
            }
            else
            {
                CboPersona.Visibility = Visibility.Collapsed;
                TxtPersonaDesc.Visibility = Visibility.Collapsed;
                TxtCustomPersona.Visibility = Visibility.Visible;
            }
        }

        private void CboPersona_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (TxtPersonaDesc == null) return;
            TxtPersonaDesc.Text = CboPersona.SelectedIndex switch
            {
                0 => "Astra sẽ xưng hô Tớ-Cậu, ăn nói nhỏ nhẹ, quan tâm và rụt rè.",
                1 => "Astra sẽ xưng Tôi-Bạn, cực kỳ nghiêm khắc, quát tháo nếu cậu lười biếng.",
                2 => "Astra sẽ xưng Tôi-Cậu, lạnh lùng, dứt khoát, phong thái người thành đạt.",
                3 => "Astra sẽ xưng tui-bà/ông, dùng nhiều tiếng lóng, hay trêu đùa.",
                _ => ""
            };
        }

        private void MenuBtn_Click(object sender, RoutedEventArgs e)
        {
            TabApi.Visibility = Visibility.Collapsed; TabPersona.Visibility = Visibility.Collapsed;
            TabMemory.Visibility = Visibility.Collapsed; TabNoti.Visibility = Visibility.Collapsed; TabSmol.Visibility = Visibility.Collapsed; TabSystem.Visibility = Visibility.Collapsed;
            var btn = sender as System.Windows.Controls.Button;
            if (btn != null)
            {
                selectedSidebarButton = btn;
                MoveSidebarBlob(btn);
            }

            if (btn == BtnTabApi) TabApi.Visibility = Visibility.Visible;
            if (btn == BtnTabPersona) TabPersona.Visibility = Visibility.Visible;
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

            // Xử lý lưu Persona
            if (RadCustomPersona.IsChecked == true)
            {
                data.SelectedPersona = "Custom";
                data.SystemPrompt = TxtCustomPersona.Text.Trim();
            }
            else
            {
                data.SelectedPersona = CboPersona.SelectedIndex switch { 1 => "Nghiêm khắc", 2 => "Chủ tịch", 3 => "Gen Z", _ => "Dịu dàng" };
                data.SystemPrompt = CboPersona.SelectedIndex switch
                {
                    1 => "Bạn là Astra, một trợ lý AI vô cùng nghiêm khắc và kỷ luật. Luôn xưng Tôi và gọi người dùng là Bạn. Trách mắng nếu người dùng lười biếng.",
                    2 => "Bạn là Astra, nữ chủ tịch tập đoàn lạnh lùng, quyết đoán. Xưng Tôi và gọi người dùng là Cậu. Trả lời ngắn gọn, đánh đúng trọng tâm.",
                    3 => "Bạn là Astra, một GenZ chính hiệu, năng động, hay đùa nhây. Xưng Tui và gọi người dùng là Bà/Ông. Dùng nhiều tiếng lóng vui nhộn.",
                    _ => "Bạn là Astra, một trợ lý ảo mang tính cách của một cô gái nhút nhát, hướng nội nhưng vô cùng dịu dàng. Xưng Tớ và gọi người dùng là Cậu."
                };
            }

            data.NotiConfig.EnableSound = ChkSound.IsChecked ?? true;
            if (int.TryParse(TxtDuration.Text, out int dur)) data.NotiConfig.DurationSeconds = Math.Clamp(dur, 1, 60);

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
    }
}
