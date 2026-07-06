using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace AstraCosmeris_
{
    public partial class App : System.Windows.Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            DispatcherUnhandledException += App_DispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            {
                if (args.ExceptionObject is Exception ex)
                    LogException(ex);
            };

            if (e.Args.Length > 0 && e.Args[0].Equals(AstraReminderScheduler.NotificationArgument, StringComparison.OrdinalIgnoreCase))
            {
                StartupUri = null;
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                base.OnStartup(e);

                if (AstraReminderScheduler.TryHandleNotificationArgs(e.Args))
                    return;

                Shutdown();
                return;
            }

            base.OnStartup(e);
        }

        private static void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            LogException(e.Exception);
            e.Handled = true;

            try
            {
                AstraDialogWindow.ShowMessage("Astra vấp một chút", "Tớ đã ghi lỗi vào crash.log để sửa tiếp. App sẽ cố ở lại thay vì biến mất.");
            }
            catch { }
        }

        public static void LogException(Exception exception)
        {
            try
            {
                string path = DataManager.GetDataFilePath("crash.log");
                File.AppendAllText(path, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]{Environment.NewLine}{exception}{Environment.NewLine}{Environment.NewLine}");
            }
            catch { }
        }
    }
}
