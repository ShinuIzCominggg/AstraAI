using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace AstraCosmeris_
{
    public partial class PomodoroManagerWindow : Window
    {
        private readonly MainWindow parentMain;
        private readonly DispatcherTimer clock;
        private readonly Dictionary<string, PomodoroActivityRecord> activityBuffer = new(StringComparer.OrdinalIgnoreCase);
        private ObservableCollection<PomodoroPlanStep> planDraft = new();
        private ObservableCollection<PomodoroPlanStep> recoveryDraft = new();
        private PomodoroGoalPlan? draftPlan;
        private PomodoroActivitySnapshot? currentActivity;
        private PomodoroPlanStep? activeStep;
        private string sessionId = "";
        private string lastClassification = PomodoroActivityMonitor.Neutral;
        private int remainingSeconds;
        private int workSeconds;
        private int breakSeconds;
        private int clockTicks;
        private int focusSeconds;
        private int neutralSeconds;
        private int distractionSeconds;
        private int interruptedCount;
        private int returnCount;
        private bool isRunning;
        private bool isPaused;
        private bool isBreak;
        private bool lowResourceActive;
        private bool finishing;

        public PomodoroManagerWindow(MainWindow main)
        {
            InitializeComponent();
            parentMain = main;
            GoalTargetDate.SelectedDate = DateTime.Today.AddDays(7);

            clock = new DispatcherTimer(DispatcherPriority.Background)
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            clock.Tick += Clock_Tick;

            LoadConfiguration();
            RefreshAllViews();
        }

        private void LoadConfiguration()
        {
            PomodoroManagerConfig config = DataManager.Data.PomodoroManagerConfig;
            WorkMinutesText.Text = config.WorkMinutes.ToString();
            BreakMinutesText.Text = config.BreakMinutes.ToString();
            LowResourceCheck.IsChecked = config.LowResourceMode;
            MonitorActivitiesCheck.IsChecked = config.MonitorActivities;
            AudioKeywordsText.Text = string.Join(", ", config.FocusAudioKeywords);
        }

        private void RefreshAllViews()
        {
            RefreshFocusStepList();
            RefreshTodaySummary();
            RefreshMissedSteps();
            RefreshInsights();
            RefreshRules();
            RefreshPointsHeader();
        }

        private void RefreshFocusStepList()
        {
            List<PomodoroPlanStep> steps = DataManager.Data.PomodoroPlans
                .Where(plan => plan.Status == "active")
                .SelectMany(plan => plan.Steps)
                .Where(step => step.Status is "planned" or "in-progress")
                .OrderBy(step => step.ScheduledAt)
                .ToList();
            FocusStepCombo.ItemsSource = steps;
            if (steps.Count > 0) FocusStepCombo.SelectedIndex = 0;
        }

        private void StartFocus_Click(object sender, RoutedEventArgs e)
        {
            if (isRunning) return;
            if (!int.TryParse(WorkMinutesText.Text, out int workMinutes) || workMinutes < 1 || workMinutes > 240)
            {
                ShowStatus("Focus time must be between 1 and 240 minutes.");
                return;
            }
            if (!int.TryParse(BreakMinutesText.Text, out int breakMinutes) || breakMinutes < 0 || breakMinutes > 60)
            {
                ShowStatus("Break time must be between 0 and 60 minutes.");
                return;
            }

            PomodoroManagerConfig config = DataManager.Data.PomodoroManagerConfig;
            config.WorkMinutes = workMinutes;
            config.BreakMinutes = breakMinutes;
            config.LowResourceMode = LowResourceCheck.IsChecked ?? true;
            config.MonitorActivities = MonitorActivitiesCheck.IsChecked ?? true;
            config.MinimalFocusUntil = DateTime.Now.AddMinutes(workMinutes + breakMinutes + 2);

            activeStep = FocusStepCombo.SelectedItem as PomodoroPlanStep;
            string taskTitle = activeStep?.Title ?? QuickTaskText.Text.Trim();
            if (string.IsNullOrWhiteSpace(taskTitle)) taskTitle = "Quick focus session";

            sessionId = DataManager.StartPomodoroSession(taskTitle, workMinutes, "pomodoro-manager");
            PomodoroSession? session = FindSession();
            if (session != null)
            {
                session.PlanStepId = activeStep?.Id ?? "";
                session.BreakMinutes = breakMinutes;
                session.UpdatedAt = DateTime.Now;
            }
            if (activeStep != null)
            {
                activeStep.Status = "in-progress";
                activeStep.UpdatedAt = DateTime.Now;
            }
            DataManager.SaveData();

            workSeconds = workMinutes * 60;
            breakSeconds = breakMinutes * 60;
            remainingSeconds = workSeconds;
            clockTicks = 0;
            focusSeconds = 0;
            neutralSeconds = 0;
            distractionSeconds = 0;
            interruptedCount = 0;
            returnCount = 0;
            lastClassification = PomodoroActivityMonitor.Neutral;
            activityBuffer.Clear();
            isBreak = false;
            isPaused = false;
            isRunning = true;
            finishing = false;

            OverlayModeText.Text = "FOCUS";
            OverlayTaskText.Text = taskTitle;
            PauseButton.Content = "PAUSE";
            FocusOverlay.Visibility = Visibility.Visible;
            UpdateClockDisplay();

            if (config.LowResourceMode)
            {
                parentMain.EnterMinimalPomodoroMode(this);
                lowResourceActive = true;
            }
            else
            {
                parentMain.isFocusMode = true;
                parentMain.Hide();
            }

            clock.Start();
        }

        private void Clock_Tick(object? sender, EventArgs e)
        {
            if (!isRunning || isPaused) return;

            remainingSeconds--;
            clockTicks++;

            if (!isBreak && (MonitorActivitiesCheck.IsChecked ?? true) && clockTicks % 3 == 0)
                SampleActivity(3);

            UpdateClockDisplay();
            if (remainingSeconds > 0) return;

            if (isBreak)
            {
                FinishBreak();
                return;
            }

            CompleteWorkSession();
        }

        private void SampleActivity(int seconds)
        {
            currentActivity = PomodoroActivityMonitor.Capture();
            string classification = currentActivity.Classification == PomodoroActivityMonitor.Review
                ? PomodoroActivityMonitor.Neutral
                : currentActivity.Classification;

            if (classification is PomodoroActivityMonitor.Focus or PomodoroActivityMonitor.FocusAudio)
                focusSeconds += seconds;
            else if (classification == PomodoroActivityMonitor.Distracting)
                distractionSeconds += seconds;
            else
                neutralSeconds += seconds;

            if (classification == PomodoroActivityMonitor.Distracting && lastClassification != PomodoroActivityMonitor.Distracting)
                interruptedCount++;
            else if (lastClassification == PomodoroActivityMonitor.Distracting &&
                     classification is PomodoroActivityMonitor.Focus or PomodoroActivityMonitor.FocusAudio)
                returnCount++;
            lastClassification = classification;

            if (!activityBuffer.TryGetValue(currentActivity.ActivityKey, out PomodoroActivityRecord? record))
            {
                record = new PomodoroActivityRecord
                {
                    SessionId = sessionId,
                    ProcessName = currentActivity.ProcessName,
                    WindowTitle = currentActivity.WindowTitle,
                    ActivityKey = currentActivity.ActivityKey,
                    Classification = currentActivity.Classification,
                    IsMedia = currentActivity.IsMedia,
                    DetectedAt = DateTime.Now
                };
                activityBuffer[currentActivity.ActivityKey] = record;
            }
            record.Seconds += seconds;
            record.Classification = currentActivity.Classification;

            string marker = currentActivity.Classification switch
            {
                PomodoroActivityMonitor.Focus => "✓ focus",
                PomodoroActivityMonitor.FocusAudio => "♫ focus audio",
                PomodoroActivityMonitor.Distracting => "! distracting",
                PomodoroActivityMonitor.Review => "? media needs context",
                _ => "• neutral"
            };
            OverlayActivityText.Text = $"{marker}: {currentActivity.DisplayName}";
            OverlayReviewButtons.Visibility = currentActivity.NeedsReview ? Visibility.Visible : Visibility.Collapsed;
            CurrentActivityText.Text = currentActivity.DisplayName;
            CurrentClassificationText.Text = $"Current classification: {marker}";
        }

        private void CompleteWorkSession()
        {
            PersistSession(completed: true, abandonReason: "");
            if (breakSeconds > 0)
            {
                isBreak = true;
                remainingSeconds = breakSeconds;
                OverlayModeText.Text = "BREAK";
                OverlayTaskText.Text = "Nice work. Breathe, stretch, drink water.";
                OverlayReviewButtons.Visibility = Visibility.Collapsed;
                OverlayActivityText.Text = "Activity scoring pauses during the break.";
                PauseButton.Content = "PAUSE";
                isPaused = false;
                UpdateClockDisplay();
            }
            else
            {
                FinishBreak();
            }
        }

        private void FinishBreak()
        {
            clock.Stop();
            isRunning = false;
            isBreak = false;
            ExitFocusEnvironment();
            FocusOverlay.Visibility = Visibility.Collapsed;
            RefreshAllViews();
            new AstraNotificationWindow("🍅 Focus session complete", "The timer is done and Astra has restored the normal app.").Show();
        }

        private void PersistSession(bool completed, string abandonReason)
        {
            if (finishing) return;
            finishing = true;
            PomodoroSession? session = FindSession();
            if (session != null)
            {
                session.Completed = completed;
                session.EndedAt = DateTime.Now;
                session.FocusSeconds = focusSeconds;
                session.NeutralSeconds = neutralSeconds;
                session.DistractionSeconds = distractionSeconds;
                session.InterruptedCount = interruptedCount;
                session.ReturnCount = returnCount;
                session.AbandonReason = abandonReason;
                session.PointsEarned = CalculateSessionPoints(completed);
                session.UpdatedAt = DateTime.Now;

                if (completed)
                {
                    string today = DateTime.Today.ToString("yyyy-MM-dd");
                    if (!DataManager.Data.Stats.ContainsKey(today)) DataManager.Data.Stats[today] = new DailyStat();
                    DataManager.Data.Stats[today].PomodorosCompleted++;
                    DataManager.Data.Stats[today].UpdatedAt = DateTime.Now;
                    DataManager.Data.PomodoroManagerConfig.TotalPoints += session.PointsEarned;
                }
            }

            foreach (PomodoroActivityRecord record in activityBuffer.Values)
                DataManager.Data.PomodoroActivityRecords.Add(record);

            if (activeStep != null)
            {
                if (completed)
                {
                    int completedForStep = DataManager.Data.PomodoroSessions.Count(item =>
                        item.Completed && item.PlanStepId == activeStep.Id);
                    if (completedForStep >= Math.Max(1, activeStep.PlannedPomodoros))
                    {
                        activeStep.Status = "completed";
                        activeStep.CompletedAt = DateTime.Now;
                    }
                    else
                    {
                        activeStep.Status = "planned";
                    }
                }
                else
                {
                    activeStep.Status = "missed";
                    activeStep.MissReason = abandonReason;
                }
                activeStep.UpdatedAt = DateTime.Now;
            }

            DataManager.SaveData();
        }

        private int CalculateSessionPoints(bool completed)
        {
            int points = completed ? 100 : 0;
            points += focusSeconds / 30;
            points += returnCount * 5;
            points -= distractionSeconds / 20;
            return Math.Max(0, points);
        }

        private PomodoroSession? FindSession() => DataManager.Data.PomodoroSessions.FirstOrDefault(item => item.Id == sessionId);

        private void UpdateClockDisplay()
        {
            OverlayTimerText.Text = TimeSpan.FromSeconds(Math.Max(0, remainingSeconds)).ToString(@"mm\:ss");
            OverlayPointsText.Text = $"{CalculateSessionPoints(completed: false)} live points · {returnCount} returns";
        }

        private void Pause_Click(object sender, RoutedEventArgs e)
        {
            if (!isRunning) return;
            isPaused = !isPaused;
            PauseButton.Content = isPaused ? "RESUME" : "PAUSE";
            if (isPaused)
            {
                interruptedCount++;
                OverlayModeText.Text = isBreak ? "BREAK PAUSED" : "FOCUS PAUSED";
            }
            else
            {
                returnCount++;
                OverlayModeText.Text = isBreak ? "BREAK" : "FOCUS";
            }
        }

        private void StopFocus_Click(object sender, RoutedEventArgs e)
        {
            if (!isRunning) return;
            if (!isBreak && !AstraDialogWindow.Confirm(
                    "Stop this focus session?",
                    "Astra will save it as interrupted and place the task in Recovery.",
                    "Stop and recover later",
                    "Keep focusing"))
                return;

            clock.Stop();
            if (!isBreak) PersistSession(completed: false, abandonReason: "Stopped before completion");
            isRunning = false;
            isBreak = false;
            ExitFocusEnvironment();
            FocusOverlay.Visibility = Visibility.Collapsed;
            ManagerTabs.SelectedIndex = 2;
            RefreshAllViews();
        }

        private void ExitFocusEnvironment()
        {
            DataManager.Data.PomodoroManagerConfig.MinimalFocusUntil = DateTime.MinValue;
            DataManager.SaveData();
            if (lowResourceActive)
            {
                parentMain.ExitMinimalPomodoroMode(this);
                lowResourceActive = false;
            }
            else
            {
                parentMain.isFocusMode = false;
                parentMain.Show();
                parentMain.Topmost = true;
            }
            finishing = false;
        }

        private async void BuildDraft_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(GoalText.Text))
            {
                PlanStatusText.Text = "Write a goal first.";
                return;
            }

            int workMinutes = int.TryParse(WorkMinutesText.Text, out int parsed) ? parsed : 25;
            if (sender is System.Windows.Controls.Button button)
            {
                button.IsEnabled = false;
                button.Content = "BUILDING...";
            }
            (PomodoroGoalPlan plan, bool usedAi, string note) = await PomodoroPlanningService.BuildSmartDraftAsync(
                GoalText.Text,
                GoalTargetDate.SelectedDate ?? DateTime.Today.AddDays(7),
                workMinutes);
            draftPlan = plan;
            planDraft = new ObservableCollection<PomodoroPlanStep>(draftPlan.Steps);
            PlanDraftGrid.ItemsSource = planDraft;
            PlanStatusText.Text = $"{note} {planDraft.Count} editable steps, {planDraft.Sum(step => step.EstimateMinutes)} estimated minutes.";
            if (sender is System.Windows.Controls.Button completedButton)
            {
                completedButton.IsEnabled = true;
                completedButton.Content = "BUILD DRAFT";
            }
        }

        private void SavePlan_Click(object sender, RoutedEventArgs e)
        {
            if (draftPlan == null || planDraft.Count == 0)
            {
                PlanStatusText.Text = "Build a draft before saving.";
                return;
            }

            PlanDraftGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            PlanDraftGrid.CommitEdit(DataGridEditingUnit.Row, true);
            draftPlan.Steps = planDraft.Where(step => !string.IsNullOrWhiteSpace(step.Title)).ToList();
            if (draftPlan.Steps.Count == 0)
            {
                PlanStatusText.Text = "Keep at least one clear step.";
                return;
            }
            if (!AstraDialogWindow.Confirm(
                    "Save this plan?",
                    $"Astra will add {draftPlan.Steps.Count} reviewed steps to its own Calendar.",
                    "Save plan",
                    "Review again"))
                return;

            PomodoroPlanningService.SaveConfirmedPlan(draftPlan);
            PlanStatusText.Text = "Saved to Astra Calendar. Nothing was changed before your confirmation.";
            draftPlan = null;
            planDraft = new ObservableCollection<PomodoroPlanStep>();
            PlanDraftGrid.ItemsSource = planDraft;
            RefreshAllViews();
        }

        private void RefreshMissedSteps()
        {
            List<PomodoroPlanStep> missed = PomodoroPlanningService.FindMissedSteps();
            MissedStepsGrid.ItemsSource = missed;
            if (missed.Count > 0) MissedStepsGrid.SelectedIndex = 0;
            RecoveryStatusText.Text = missed.Count == 0
                ? "No missed planned steps."
                : $"{missed.Count} step(s) can be recovered.";
        }

        private void BuildRecovery_Click(object sender, RoutedEventArgs e)
        {
            List<PomodoroPlanStep> selected = MissedStepsGrid.SelectedItems.Cast<PomodoroPlanStep>().ToList();
            if (selected.Count == 0)
            {
                RecoveryStatusText.Text = "Select the important missed work first.";
                return;
            }
            string reason = RecoveryReasonCombo.SelectedItem is ComboBoxItem item
                ? item.Content?.ToString() ?? "Plan changed"
                : RecoveryReasonCombo.Text.Trim();
            if (string.IsNullOrWhiteSpace(reason)) reason = "Plan changed";

            recoveryDraft = new ObservableCollection<PomodoroPlanStep>(PomodoroPlanningService.BuildRecoveryDraft(selected, reason));
            RecoveryDraftGrid.ItemsSource = recoveryDraft;
            RecoveryStatusText.Text = "Review the dates. Astra has not changed the original plan yet.";
        }

        private void ConfirmRecovery_Click(object sender, RoutedEventArgs e)
        {
            if (recoveryDraft.Count == 0)
            {
                RecoveryStatusText.Text = "Generate a recovery preview first.";
                return;
            }
            RecoveryDraftGrid.CommitEdit(DataGridEditingUnit.Cell, true);
            RecoveryDraftGrid.CommitEdit(DataGridEditingUnit.Row, true);
            if (!AstraDialogWindow.Confirm(
                    "Apply the recovery schedule?",
                    $"Only these {recoveryDraft.Count} reviewed steps will move. Recovery earns 20 points.",
                    "Apply schedule",
                    "Not yet"))
                return;

            PomodoroPlanningService.ConfirmRecovery(recoveryDraft);
            recoveryDraft.Clear();
            RecoveryStatusText.Text = "Recovery applied to Astra Calendar. Welcome back.";
            RefreshAllViews();
        }

        private void RefreshTodaySummary()
        {
            List<PomodoroSession> today = DataManager.Data.PomodoroSessions
                .Where(session => session.Source == "pomodoro-manager" && session.StartedAt.Date == DateTime.Today)
                .ToList();
            TodaySessionsText.Text = today.Count.ToString();
            TodayFocusText.Text = Math.Round(today.Sum(session => session.FocusSeconds) / 60d).ToString("0");
            TodayReturnText.Text = today.Sum(session => session.ReturnCount).ToString();
            TodayPointsText.Text = today.Sum(session => session.PointsEarned).ToString();
        }

        private void RefreshInsights()
        {
            PomodoroWeeklyReport report = PomodoroPlanningService.BuildWeeklyReport();
            WeekCompleteText.Text = $"{report.SessionsCompleted}/{report.SessionsStarted}";
            WeekFocusText.Text = report.FocusMinutes.ToString();
            WeekDistractText.Text = report.DistractionMinutes.ToString();
            WeekReturnText.Text = report.ReturnCount.ToString();
            WeekPointsText.Text = report.Points.ToString();
            BestWindowText.Text = $"Best focus window: {report.BestFocusWindow}";
            DelayReasonText.Text = $"Most common recorded delay: {report.CommonDelayReason}";
            WeekSuggestionText.Text = report.Suggestion;
        }

        private void RefreshInsights_Click(object sender, RoutedEventArgs e) => RefreshInsights();

        private void RefreshRules()
        {
            ActivityRulesGrid.ItemsSource = DataManager.Data.PomodoroActivityRules
                .OrderByDescending(rule => rule.UpdatedAt)
                .ToList();
        }

        private void MarkFocus_Click(object sender, RoutedEventArgs e) => MarkCurrentActivity(PomodoroActivityMonitor.Focus);
        private void MarkFocusAudio_Click(object sender, RoutedEventArgs e) => MarkCurrentActivity(PomodoroActivityMonitor.FocusAudio);
        private void MarkNeutral_Click(object sender, RoutedEventArgs e) => MarkCurrentActivity(PomodoroActivityMonitor.Neutral);
        private void MarkDistracting_Click(object sender, RoutedEventArgs e) => MarkCurrentActivity(PomodoroActivityMonitor.Distracting);

        private void MarkCurrentActivity(string classification)
        {
            if (currentActivity == null || currentActivity.ProcessName == "Unknown")
            {
                CurrentClassificationText.Text = "Start a focus session first; Astra classifies the last sampled activity, not its own window.";
                return;
            }
            PomodoroActivityMonitor.CreateRule(currentActivity, classification);
            CurrentActivityText.Text = currentActivity.DisplayName;
            CurrentClassificationText.Text = $"Saved local rule: {classification}";
            OverlayReviewButtons.Visibility = Visibility.Collapsed;
            RefreshRules();
        }

        private void SaveKeywords_Click(object sender, RoutedEventArgs e)
        {
            DataManager.Data.PomodoroManagerConfig.FocusAudioKeywords = AudioKeywordsText.Text
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(50)
                .ToList();
            DataManager.SaveData();
            CurrentClassificationText.Text = "Focus-audio keywords saved locally.";
        }

        private void DeleteRule_Click(object sender, RoutedEventArgs e)
        {
            if (ActivityRulesGrid.SelectedItem is not PomodoroActivityRule rule) return;
            DataManager.Data.PomodoroActivityRules.Remove(rule);
            DataManager.SaveData();
            RefreshRules();
        }

        private void RefreshPointsHeader()
        {
            int points = DataManager.Data.PomodoroManagerConfig.TotalPoints;
            int level = points / 500 + 1;
            string rank = level switch
            {
                1 => "Seedling",
                2 => "Sprout",
                3 => "Tomato Keeper",
                4 => "Focus Gardener",
                _ => "Deep Work Grove"
            };
            HeaderPointsText.Text = $"{points} pts · {rank} · Lv {level}";
        }

        private void ShowStatus(string text)
        {
            FocusStatusText.Text = text;
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
                DragMove();
        }

        private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

        private void Close_Click(object sender, RoutedEventArgs e) => Close();

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (isRunning && !AstraDialogWindow.Confirm(
                    "Close Pomodoro Manager?",
                    "The active focus session will be saved as interrupted.",
                    "Close and save",
                    "Stay"))
            {
                e.Cancel = true;
                return;
            }

            if (isRunning && !isBreak)
                PersistSession(completed: false, abandonReason: "Manager closed before completion");
            clock.Stop();
            isRunning = false;
            ExitFocusEnvironment();
            base.OnClosing(e);
        }
    }
}
