using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace AstraCosmeris_
{
    public static class AstraReminderScheduler
    {
        private const string NotifyArg = "--astra-notify";

        public static string NotificationArgument => NotifyArg;

        public static string Schedule(string title, string message, DateTime dueAt, string source)
        {
            DataManager.NormalizeData();
            if (!DataManager.Data.AgentConfig.EnableScheduledNotifications)
                return "Scheduled notifications are off in Agent settings.";

            int leadMinutes = Math.Clamp(DataManager.Data.AgentConfig.ReminderLeadMinutes, 0, 1440);
            DateTime notifyAt = leadMinutes == 0 ? dueAt : dueAt.AddMinutes(-leadMinutes);
            if (notifyAt <= DateTime.Now.AddMinutes(1) && dueAt > DateTime.Now.AddMinutes(1))
                notifyAt = dueAt;

            var notification = new AstraScheduledNotification
            {
                Title = string.IsNullOrWhiteSpace(title) ? "Astra reminder" : title.Trim(),
                Message = string.IsNullOrWhiteSpace(message) ? title.Trim() : message.Trim(),
                Source = string.IsNullOrWhiteSpace(source) ? "calendar" : source.Trim(),
                DueAt = dueAt,
                NotifyAt = notifyAt,
                Status = "pending"
            };

            notification.SchedulerTaskName = @"AstraCosmeris\AstraNotify_" + notification.Id[..8];

            if (notifyAt <= DateTime.Now.AddMinutes(1))
            {
                notification.Status = "app-only";
                notification.Details = $"Astra will handle this in-app at {notifyAt:HH:mm} because Windows Task Scheduler needs more than about 1 minute of lead time.";
                DataManager.Data.ScheduledNotifications.Add(notification);
                DataManager.SaveData();
                return notification.Details;
            }

            string? exePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            {
                notification.Status = "failed";
                notification.Details = "Could not find Astra executable for background notification.";
                DataManager.Data.ScheduledNotifications.Add(notification);
                DataManager.SaveData();
                return notification.Details;
            }

            string action = $"\"{exePath}\" {NotifyArg} {EncodeArgument(notification.Title)} {EncodeArgument(notification.Message)} {notification.Id}";
            bool created = TryCreateWindowsTask(notification.SchedulerTaskName, action, notifyAt, out string details);
            notification.Status = created ? "scheduled" : "failed";
            notification.Details = details;
            DataManager.Data.ScheduledNotifications.Add(notification);
            DataManager.SaveData();

            return created
                ? $"Scheduled background notification for {notifyAt:yyyy-MM-dd HH:mm}."
                : $"Could not schedule background notification: {details}";
        }

        public static void EnsureCalendarNotifications(int daysAhead = 14)
        {
            DataManager.NormalizeData();
            if (!DataManager.Data.AgentConfig.EnableScheduledNotifications)
                return;

            DateTime today = DateTime.Today;
            DateTime until = today.AddDays(Math.Clamp(daysAhead, 1, 60));

            foreach (var kvp in DataManager.Data.Tasks.ToList())
            {
                if (!DateTime.TryParse(kvp.Key, out DateTime day) || day < today || day > until)
                    continue;

                string[] lines = (kvp.Value ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string line in lines)
                {
                    Match match = Regex.Match(line.Trim(), @"^\[(?<time>\d{2}:\d{2})\]\s*(?<title>.+)$");
                    if (!match.Success || !TimeSpan.TryParse(match.Groups["time"].Value, out TimeSpan time))
                        continue;

                    DateTime dueAt = day.Date.Add(time);
                    string title = match.Groups["title"].Value.Trim();
                    ScheduleIfMissing("Astra calendar", title, dueAt, "calendar_task");
                }
            }

            foreach (AstraEvent astraEvent in DataManager.Data.Events.ToList())
            {
                if (astraEvent.Date < DateTime.Now || astraEvent.Date.Date > until)
                    continue;

                if (astraEvent.Date.TimeOfDay == TimeSpan.Zero)
                    continue;

                ScheduleIfMissing("Astra event", astraEvent.Title, astraEvent.Date, "calendar_event");
            }
        }

        private static void ScheduleIfMissing(string title, string message, DateTime dueAt, string source)
        {
            bool exists = DataManager.Data.ScheduledNotifications.Any(n =>
                n.Source == source &&
                n.DueAt == dueAt &&
                n.Message.Equals(message, StringComparison.OrdinalIgnoreCase) &&
                n.Status is "pending" or "scheduled" or "shown" or "app-only");

            if (!exists)
                Schedule(title, message, dueAt, source);
        }

        public static bool TryHandleNotificationArgs(string[] args)
        {
            if (args.Length < 3 || !args[0].Equals(NotifyArg, StringComparison.OrdinalIgnoreCase))
                return false;

            DataManager.LoadData();

            if (DataManager.Data.PomodoroManagerConfig.MinimalFocusUntil > DateTime.Now)
            {
                System.Windows.Application.Current.Shutdown();
                return true;
            }

            string title = DecodeArgument(args[1]);
            string message = DecodeArgument(args[2]);
            string id = args.Length >= 4 ? args[3] : "";

            MarkShown(id);

            var notification = new AstraNotificationWindow(
                string.IsNullOrWhiteSpace(title) ? "Astra reminder" : title,
                string.IsNullOrWhiteSpace(message) ? "It is time." : message);
            notification.Closed += (_, _) => System.Windows.Application.Current.Shutdown();
            notification.Show();
            return true;
        }

        private static bool TryCreateWindowsTask(string taskName, string action, DateTime notifyAt, out string details)
        {
            details = "";
            try
            {
                using var process = new Process();
                process.StartInfo = new ProcessStartInfo("schtasks.exe")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                process.StartInfo.ArgumentList.Add("/Create");
                process.StartInfo.ArgumentList.Add("/TN");
                process.StartInfo.ArgumentList.Add(taskName);
                process.StartInfo.ArgumentList.Add("/SC");
                process.StartInfo.ArgumentList.Add("ONCE");
                process.StartInfo.ArgumentList.Add("/SD");
                process.StartInfo.ArgumentList.Add(notifyAt.ToString("MM/dd/yyyy"));
                process.StartInfo.ArgumentList.Add("/ST");
                process.StartInfo.ArgumentList.Add(notifyAt.ToString("HH:mm"));
                process.StartInfo.ArgumentList.Add("/TR");
                process.StartInfo.ArgumentList.Add(action);
                process.StartInfo.ArgumentList.Add("/F");

                process.Start();
                string stdout = process.StandardOutput.ReadToEnd();
                string stderr = process.StandardError.ReadToEnd();
                process.WaitForExit(8000);

                details = string.Join(" ", new[] { stdout.Trim(), stderr.Trim() }.Where(s => !string.IsNullOrWhiteSpace(s)));
                return process.ExitCode == 0;
            }
            catch (Exception ex)
            {
                details = ex.Message;
                return false;
            }
        }

        private static void MarkShown(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return;

            var notification = DataManager.Data.ScheduledNotifications.FirstOrDefault(n => n.Id == id);
            if (notification == null) return;

            notification.Status = "shown";
            notification.ShownAt = DateTime.Now;
            DataManager.SaveData();
        }

        private static string EncodeArgument(string value)
        {
            string base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? ""));
            return base64.TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        private static string DecodeArgument(string value)
        {
            try
            {
                string padded = value.Replace('-', '+').Replace('_', '/');
                padded = padded.PadRight(padded.Length + ((4 - padded.Length % 4) % 4), '=');
                return Encoding.UTF8.GetString(Convert.FromBase64String(padded));
            }
            catch
            {
                return "";
            }
        }
    }
}
