using System.Windows;
using System.Windows.Input;

namespace AstraCosmeris_
{
    public partial class OnboardingWindow : Window
    {
        public OnboardingWindow()
        {
            InitializeComponent();
            CboProvider.SelectedIndex = 0; // Mặc định chọn Groq
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left) this.DragMove();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            System.Windows.Application.Current.Shutdown();
        }

        private void BtnTrial_Click(object sender, RoutedEventArgs e)
        {
            DataManager.Data.ApiKey = "";
            DataManager.Data.ApiProvider = "Groq";
            DataManager.Data.ApiModel = DataManager.GetDefaultModelForProvider(DataManager.Data.ApiProvider);
            DataManager.Data.ApiKeysByProvider.Remove(DataManager.Data.ApiProvider);
            DataManager.Data.ApiModelsByProvider[DataManager.Data.ApiProvider] = DataManager.Data.ApiModel;

            DataManager.SaveData();
            AstraDialogWindow.ShowMessage("Cánh cửa đã mở hé", "Astra sẽ dạo bước với Groq trước. Khi có key riêng, cậu có thể đổi trong Dòng sao AI.");
            this.Close();
        }

        private void BtnStart_Click(object sender, RoutedEventArgs e)
        {
            string key = TxtApiKey.Password.Trim();
            if (string.IsNullOrEmpty(key))
            {
                AstraDialogWindow.ShowMessage("Thiếu API key", "Cậu quên nhập API Key kìa.");
                return;
            }

            string provider = CboProvider.SelectedIndex switch
            {
                1 => "OpenAI",
                2 => "Gemini",
                3 => "Claude",
                4 => "OpenRouter",
                5 => "Mistral",
                6 => "DeepSeek",
                7 => "xAI",
                _ => "Groq"
            };
            string model = DataManager.GetDefaultModelForProvider(provider);

            DataManager.Data.ApiKey = key;
            DataManager.Data.ApiProvider = provider;
            DataManager.Data.ApiModel = model;
            DataManager.Data.ApiKeysByProvider[provider] = key;
            DataManager.Data.ApiModelsByProvider[provider] = model;

            DataManager.SaveData();
            AstraDialogWindow.ShowMessage("Dòng sao đã nối", "Astra đã sẵn sàng. Đ-đừng bắt tớ chờ lâu quá đó.");
            this.Close();
        }
    }
}
