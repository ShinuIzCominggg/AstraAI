using System;
using System.IO;
using System.Linq;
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
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                base.OnStartup(e);

                DataManager.LoadData();
                LanguageManager.EnsureLanguageFiles();
                LanguageManager.InstallAutomaticLocalization();
                if (!DataManager.HasFinishedOnboarding)
                {
                    Shutdown();
                    return;
                }

                if (AstraReminderScheduler.TryHandleNotificationArgs(e.Args))
                    return;

                Shutdown();
                return;
            }

            if (e.Args.Length > 0 && e.Args[0].Equals("--preview-onboarding", StringComparison.OrdinalIgnoreCase))
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                base.OnStartup(e);

                DataManager.LoadData();
                LanguageManager.EnsureLanguageFiles();
                LanguageManager.InstallAutomaticLocalization();
                new AstraSplashWindow().ShowDialog();
                new OnboardingWindow(previewMode: true).ShowDialog();
                Shutdown();
                return;
            }

            if (e.Args.Length > 0 && e.Args[0].Equals("--preview-pomodoro-manager", StringComparison.OrdinalIgnoreCase))
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                base.OnStartup(e);
                DataManager.LoadData();
                LanguageManager.EnsureLanguageFiles();
                LanguageManager.InstallAutomaticLocalization();

                var previewMain = new MainWindow();
                previewMain.Hide();
                new PomodoroManagerWindow(previewMain).ShowDialog();
                previewMain.forceClose = true;
                previewMain.Close();
                Shutdown();
                return;
            }

            if (e.Args.Length > 0 && e.Args[0].Equals("--smoke-pomodoro-manager", StringComparison.OrdinalIgnoreCase))
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                base.OnStartup(e);
                DataManager.LoadData();
                PomodoroGoalPlan draft = PomodoroPlanningService.BuildDraft(
                    "Prepare for an important exam",
                    DateTime.Today.AddDays(7),
                    25);
                bool valid = draft.Steps.Count is >= 4 and <= 8 &&
                             draft.Steps.All(step => step.EstimateMinutes > 0 && step.PlannedPomodoros > 0) &&
                             draft.Steps.Select(step => step.Id).Distinct().Count() == draft.Steps.Count;
                Shutdown(valid ? 0 : 4);
                return;
            }

            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            base.OnStartup(e);
            DataManager.LoadData();
            LanguageManager.EnsureLanguageFiles();
            LanguageManager.InstallAutomaticLocalization();
            RandomThoughtManager.EnsureEditableFiles();

            bool completedOnboardingThisRun = false;
            if (!DataManager.HasFinishedOnboarding)
            {
                OnboardingSnapshot snapshot = OnboardingSnapshot.Capture();
                new AstraSplashWindow().ShowDialog();

                bool completed = new OnboardingWindow().ShowDialog() == true && DataManager.HasFinishedOnboarding;
                if (!completed)
                {
                    snapshot.Restore();
                    Shutdown();
                    return;
                }

                completedOnboardingThisRun = true;
                DataManager.LoadData();
            }

            var mainWindow = new MainWindow();
            MainWindow = mainWindow;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            LanguageManager.ApplyToVisualTree(mainWindow);
            mainWindow.Show();

            if (completedOnboardingThisRun || !DataManager.Data.Facts.ContainsKey(DataManager.TutorialMemoryKey))
            {
                mainWindow.Dispatcher.BeginInvoke(
                    new Action(() => GuidanceManager.StartFirstRunGuidance(mainWindow)),
                    DispatcherPriority.ApplicationIdle);
            }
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

        private sealed class OnboardingSnapshot
        {
            private readonly bool databaseExisted;
            private readonly string databasePath;
            private readonly string databaseText;

            private OnboardingSnapshot(bool databaseExisted, string databasePath, string databaseText)
            {
                this.databaseExisted = databaseExisted;
                this.databasePath = databasePath;
                this.databaseText = databaseText;
            }

            public static OnboardingSnapshot Capture()
            {
                string path = DataManager.GetDataFilePath("astra_database.json");
                bool existed = File.Exists(path);
                return new OnboardingSnapshot(existed, path, existed ? File.ReadAllText(path) : "");
            }

            public void Restore()
            {
                try
                {
                    if (databaseExisted)
                    {
                        File.WriteAllText(databasePath, databaseText);
                    }
                    else if (File.Exists(databasePath))
                    {
                        File.Delete(databasePath);
                    }

                    DataManager.LoadData();
                }
                catch (Exception ex)
                {
                    LogException(ex);
                }
            }
        }
    }
}
