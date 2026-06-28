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
            DataManager.Data.ApiModel = "llama-3.1-8b-instant";

            DataManager.SaveData();
            AstraDialogWindow.ShowMessage("Đã bật dùng thử", "Hãy trải nghiệm Astra nhé!");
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

            DataManager.Data.ApiKey = key;
            DataManager.Data.ApiProvider = CboProvider.SelectedIndex switch
            {
                1 => "OpenAI",
                2 => "Gemini",
                _ => "Groq"
            };

            DataManager.SaveData();
            AstraDialogWindow.ShowMessage("Kết nối thành công", "Astra đã sẵn sàng.");
            this.Close();
        }
    }
}
