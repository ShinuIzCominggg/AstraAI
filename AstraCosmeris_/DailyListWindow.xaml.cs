using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace AstraCosmeris_
{
    public partial class DailyListWindow : Window
    {
        private DateTime currentDate;
        public ObservableCollection<AstraEvent> DailyEvents { get; set; } = new ObservableCollection<AstraEvent>();

        public DailyListWindow(DateTime date)
        {
            InitializeComponent();
            AstraWindowTransitions.EnableSoftClose(this);
            currentDate = date;
            TxtTitle.Text = LanguageManager.Format("runtime.date.title", "📅 Date {0:dd/MM/yyyy}", date);
            LoadData();
        }

        private void LoadData()
        {
            string dateKey = currentDate.ToString("yyyy-MM-dd");

            // 1. TẢI CÔNG VIỆC (TASKS)
            if (DataManager.Data.Tasks.TryGetValue(dateKey, out string? taskText) && !string.IsNullOrWhiteSpace(taskText))
            {
                TxtTasks.Text = taskText;
                TxtTasks.FontStyle = FontStyles.Normal;
                TxtTasks.Foreground = System.Windows.Media.Brushes.Black;
            }
            else
            {
                TxtTasks.Text = LanguageManager.T("runtime.no_tasks", "There are no tasks for this day yet.");
                TxtTasks.FontStyle = FontStyles.Italic;
                TxtTasks.Foreground = System.Windows.Media.Brushes.Gray;
            }

            // 2. TẢI SỰ KIỆN (EVENTS)
            DailyEvents.Clear();
            var events = DataManager.Data.Events.Where(e => {
                if (e.Date.Date == currentDate.Date) return true;
                if (e.Date.Date > currentDate.Date) return false;

                return e.Repeat switch
                {
                    "Hàng tuần" => e.Date.DayOfWeek == currentDate.DayOfWeek,
                    "Hàng tháng" => e.Date.Day == currentDate.Day,
                    "Hàng năm" => e.Date.Day == currentDate.Day && e.Date.Month == currentDate.Month,
                    _ => false
                };
            }).ToList();

            foreach (var ev in events) DailyEvents.Add(ev);
            EventList.ItemsSource = DailyEvents;

            // Ẩn hiện chữ "Không có sự kiện nào"
            if (DailyEvents.Count == 0)
            {
                TxtNoEvents.Visibility = Visibility.Visible;
                EventList.Visibility = Visibility.Collapsed;
            }
            else
            {
                TxtNoEvents.Visibility = Visibility.Collapsed;
                EventList.Visibility = Visibility.Visible;
            }
        }

        // 3. LOGIC NÚT XÓA SỰ KIỆN
        private void BtnDeleteEvent_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is AstraEvent ev)
            {
                if (AstraDialogWindow.Confirm(
                        LanguageManager.TranslateLiteral("Delete event?"),
                        LanguageManager.Format("runtime.event.delete.body", "Delete '{0}' from the calendar? If it repeats, the whole series will be removed.", ev.Title),
                        LanguageManager.TranslateLiteral("Delete"),
                        LanguageManager.TranslateLiteral("Keep")))
                {
                    // Trảm!
                    DataManager.Data.CloudConfig.ItemDeleted[$"event:{ev.Id}"] = true;
                    DataManager.Data.CloudConfig.ItemUpdatedAt[$"event:{ev.Id}"] = DateTime.Now;
                    DataManager.Data.Events.Remove(ev);
                    DataManager.SaveData();
                    LoadData(); // Load lại list ngay lập tức
                }
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => this.Close();

        private void Border_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left) this.DragMove();
        }
    }
}
