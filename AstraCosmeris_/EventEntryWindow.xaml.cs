using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace AstraCosmeris_
{
    public partial class EventEntryWindow : Window
    {
        private DateTime eventDate;

        public EventEntryWindow(DateTime date)
        {
            InitializeComponent();
            AstraWindowTransitions.EnableSoftClose(this);
            eventDate = date;
            TxtTitle.Text = LanguageManager.Format("runtime.event.title", "🎉 Event date: {0:dd/MM/yyyy}", date);
        }

        private async void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtEventName.Text))
            {
                AstraDialogWindow.ShowMessage("Thiếu tên sự kiện", "Cậu phải nhập tên sự kiện chứ.");
                return;
            }

            AstraEvent newEvent = new AstraEvent
            {
                Title = TxtEventName.Text.Trim(),
                Date = eventDate,
                Type = CboType.Text,
                Location = TxtLocation.Text.Trim(),
                Repeat = CboRepeat.Text,
                UpdatedAt = DateTime.Now
            };

            DataManager.Data.Events.Add(newEvent);
            DataManager.SaveData();

            TxtStatus.Text = LanguageManager.T("runtime.saved", "✅ Saved!");
            await Task.Delay(1000);
            this.Close();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => this.Close();
        private void Border_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) { if (e.ChangedButton == MouseButton.Left) this.DragMove(); }
    }
}
