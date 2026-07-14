using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace AstraCosmeris_
{
    public partial class CalendarJumpWindow : Window
    {
        private const int MinimumYear = 1;
        private const int MaximumYear = 9999;
        private int selectedMonth;

        public DateTime SelectedDate { get; private set; }

        public CalendarJumpWindow(DateTime currentDate)
        {
            InitializeComponent();
            SelectedDate = new DateTime(currentDate.Year, currentDate.Month, 1);
            selectedMonth = currentDate.Month;
            TxtYearInput.Text = currentDate.Year.ToString(CultureInfo.InvariantCulture);
            ApplyLanguage();
            RenderMonths();
        }

        private CultureInfo CalendarCulture => DataManager.Data.UiConfig.LanguageCode.Equals("vi", StringComparison.OrdinalIgnoreCase)
            ? CultureInfo.GetCultureInfo("vi-VN")
            : CultureInfo.GetCultureInfo("en-US");

        private void ApplyLanguage()
        {
            TxtTitle.Text = LanguageManager.T("calendar.jump.title", "Jump through the calendar");
            Title = TxtTitle.Text;
            LblYear.Text = LanguageManager.T("calendar.jump.year", "Year");
            BtnToday.Content = LanguageManager.T("calendar.jump.today", "Today");
            BtnCancel.Content = LanguageManager.T("calendar.jump.cancel", "Cancel");
            BtnJump.Content = LanguageManager.T("calendar.jump.go", "Jump");
        }

        private void RenderMonths()
        {
            MonthGrid.Children.Clear();
            for (int month = 1; month <= 12; month++)
            {
                System.Windows.Controls.Button button = new System.Windows.Controls.Button
                {
                    Content = CalendarCulture.TextInfo.ToTitleCase(CalendarCulture.DateTimeFormat.GetMonthName(month)),
                    Tag = month,
                    Margin = new Thickness(3),
                    Height = 40,
                    FontSize = 14,
                    FontWeight = month == selectedMonth ? FontWeights.Bold : FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(47, 50, 115)),
                    BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(47, 50, 115)),
                    BorderThickness = new Thickness(month == selectedMonth ? 3 : 1.5),
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Background = month == selectedMonth
                        ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(159, 178, 212))
                        : new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 248, 215))
                };
                button.Click += MonthButton_Click;
                MonthGrid.Children.Add(button);
            }
        }

        private void MonthButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.Button button && button.Tag is int month)
            {
                selectedMonth = month;
                RenderMonths();
            }
        }

        private void BtnYearDown_Click(object sender, RoutedEventArgs e) => AdjustYear(-1);

        private void BtnYearUp_Click(object sender, RoutedEventArgs e) => AdjustYear(1);

        private void AdjustYear(int delta)
        {
            int year = ReadYearOrCurrent();
            long adjusted = (long)year + delta;
            TxtYearInput.Text = Math.Clamp(adjusted, MinimumYear, MaximumYear).ToString(CultureInfo.InvariantCulture);
        }

        private void BtnToday_Click(object sender, RoutedEventArgs e)
        {
            DateTime today = DateTime.Today;
            SelectedDate = new DateTime(today.Year, today.Month, 1);
            DialogResult = true;
        }

        private void BtnJump_Click(object sender, RoutedEventArgs e)
        {
            SelectedDate = new DateTime(ReadYearOrCurrent(), selectedMonth, 1);
            DialogResult = true;
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }

        private int ReadYearOrCurrent()
        {
            return long.TryParse(TxtYearInput.Text.Trim(), out long year)
                ? (int)Math.Clamp(year, MinimumYear, MaximumYear)
                : DateTime.Today.Year;
        }

        private void TxtYearInput_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(char.IsDigit);
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
                DragMove();
        }
    }
}
