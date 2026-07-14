using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace AstraCosmeris_
{
    public sealed class PomodoroWeeklyReport
    {
        public int SessionsStarted { get; init; }
        public int SessionsCompleted { get; init; }
        public int FocusMinutes { get; init; }
        public int DistractionMinutes { get; init; }
        public int ReturnCount { get; init; }
        public int Points { get; init; }
        public string BestFocusWindow { get; init; } = "Not enough data yet";
        public string CommonDelayReason { get; init; } = "No delay reason recorded";
        public string Suggestion { get; init; } = "Complete a few sessions and Astra will find a useful pattern.";
    }

    public static class PomodoroPlanningService
    {
        public static async Task<(PomodoroGoalPlan Plan, bool UsedAi, string Note)> BuildSmartDraftAsync(
            string goal,
            DateTime targetDate,
            int workMinutes)
        {
            PomodoroGoalPlan fallback = BuildDraft(goal, targetDate, workMinutes);
            if (!AstraBrain.CanUseCloudBrain())
                return (fallback, false, "Local planner used because no Astra AI provider is configured.");

            try
            {
                string prompt =
                    $"Break this goal into 4 to 8 concrete, independently actionable steps: {goal}\n" +
                    $"Target date: {targetDate:yyyy-MM-dd}. Preferred Pomodoro length: {workMinutes} minutes.\n" +
                    "Return JSON only with this shape: {\"steps\":[{\"title\":\"...\",\"estimate_minutes\":25,\"priority\":1}]}. " +
                    "Priority must be 1, 2, or 3. Keep step titles in the same language as the goal.";
                string response = await AstraBrain.ThinkAndReply(
                    prompt,
                    "You are Astra's planning engine. Produce a realistic first step, avoid vague verbs, and return only valid JSON for this request.");
                string json = ExtractJson(response);
                AiPlanEnvelope? envelope = JsonSerializer.Deserialize<AiPlanEnvelope>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
                if (envelope?.Steps == null || envelope.Steps.Count < 2 || envelope.Steps.Count > 12)
                    return (fallback, false, "The AI draft was invalid, so Astra used its local planner.");

                fallback.Steps.Clear();
                DateTime start = DateTime.Now.AddHours(1);
                int availableDays = Math.Max(1, (fallback.TargetDate.Date - start.Date).Days + 1);
                for (int index = 0; index < envelope.Steps.Count; index++)
                {
                    AiPlanStep item = envelope.Steps[index];
                    if (string.IsNullOrWhiteSpace(item.Title)) continue;
                    int minutes = Math.Clamp(item.EstimateMinutes, 5, 1440);
                    int dayOffset = envelope.Steps.Count == 1
                        ? 0
                        : (int)Math.Floor(index * (availableDays - 1d) / (envelope.Steps.Count - 1d));
                    DateTime scheduled = start.Date.AddDays(dayOffset)
                        .AddHours(Math.Clamp(DataManager.Data.FocusPlan.PreferredStartHour, 8, 22));
                    int sameDayIndex = fallback.Steps.Count(step => step.ScheduledAt.Date == scheduled.Date);
                    scheduled = scheduled.AddMinutes(sameDayIndex * (Math.Clamp(workMinutes, 5, 120) + 10));
                    fallback.Steps.Add(new PomodoroPlanStep
                    {
                        Title = item.Title.Trim(),
                        EstimateMinutes = minutes,
                        PlannedPomodoros = Math.Max(1, (int)Math.Ceiling(minutes / (double)Math.Clamp(workMinutes, 5, 120))),
                        Priority = Math.Clamp(item.Priority, 1, 3),
                        ScheduledAt = scheduled,
                        Status = "planned",
                        UpdatedAt = DateTime.Now
                    });
                }

                return fallback.Steps.Count >= 2
                    ? (fallback, true, "Astra AI created the draft. Review every field before saving.")
                    : (BuildDraft(goal, targetDate, workMinutes), false, "The AI draft was incomplete, so Astra used its local planner.");
            }
            catch
            {
                return (fallback, false, "The AI provider was unavailable, so Astra used its local planner.");
            }
        }

        public static PomodoroGoalPlan BuildDraft(string goal, DateTime targetDate, int workMinutes)
        {
            string cleanGoal = string.Join(" ", (goal ?? "").Split(new[] { '\r', '\n', '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries));
            if (string.IsNullOrWhiteSpace(cleanGoal)) cleanGoal = "Finish the goal";
            workMinutes = Math.Clamp(workMinutes, 5, 120);

            List<(string Title, int Minutes, int Priority)> templates = SelectTemplate(cleanGoal);
            DateTime start = DateTime.Now.AddMinutes(30);
            start = new DateTime(start.Year, start.Month, start.Day, start.Hour, start.Minute < 30 ? 30 : 0, 0)
                .AddHours(start.Minute == 0 ? 1 : 0);
            if (start.Hour < 8 || start.Hour > 22)
                start = DateTime.Today.AddDays(1).AddHours(DataManager.Data.FocusPlan.PreferredStartHour);

            DateTime target = targetDate.Date < start.Date ? start.Date : targetDate.Date;
            int availableDays = Math.Max(1, (target.Date - start.Date).Days + 1);
            var plan = new PomodoroGoalPlan
            {
                Goal = cleanGoal,
                CreatedAt = DateTime.Now,
                TargetDate = target,
                Status = "draft"
            };

            for (int index = 0; index < templates.Count; index++)
            {
                (string title, int minutes, int priority) = templates[index];
                int dayOffset = templates.Count == 1 ? 0 : (int)Math.Floor(index * (availableDays - 1d) / (templates.Count - 1d));
                DateTime scheduled = start.Date.AddDays(dayOffset).AddHours(Math.Clamp(DataManager.Data.FocusPlan.PreferredStartHour, 8, 22));
                int sameDayIndex = plan.Steps.Count(step => step.ScheduledAt.Date == scheduled.Date);
                scheduled = scheduled.AddMinutes(sameDayIndex * (workMinutes + 10));

                plan.Steps.Add(new PomodoroPlanStep
                {
                    Title = title,
                    EstimateMinutes = minutes,
                    PlannedPomodoros = Math.Max(1, (int)Math.Ceiling(minutes / (double)workMinutes)),
                    Priority = priority,
                    ScheduledAt = scheduled,
                    Status = "planned",
                    UpdatedAt = DateTime.Now
                });
            }

            return plan;
        }

        public static void SaveConfirmedPlan(PomodoroGoalPlan plan)
        {
            plan.Status = "active";
            plan.CreatedAt = DateTime.Now;
            foreach (PomodoroPlanStep step in plan.Steps)
            {
                step.Status = "planned";
                step.EstimateMinutes = Math.Clamp(step.EstimateMinutes, 5, 1440);
                step.PlannedPomodoros = Math.Max(1, step.PlannedPomodoros);
                step.Priority = Math.Clamp(step.Priority, 1, 3);
                step.UpdatedAt = DateTime.Now;

                string dateKey = step.ScheduledAt.ToString("yyyy-MM-dd");
                string line = $"[{step.ScheduledAt:HH:mm}] 🍅 {step.Title} ({step.PlannedPomodoros} Pomodoro)";
                string existing = DataManager.Data.Tasks.TryGetValue(dateKey, out string? value) ? value : "";
                DataManager.Data.Tasks[dateKey] = string.IsNullOrWhiteSpace(existing)
                    ? line
                    : existing.TrimEnd() + Environment.NewLine + line;
                DataManager.Data.CloudConfig.ItemUpdatedAt[$"tasks:{dateKey}"] = DateTime.Now;

                if (step.ScheduledAt > DateTime.Now)
                    AstraReminderScheduler.Schedule("Astra focus plan", step.Title, step.ScheduledAt, "pomodoro_manager");
            }

            DataManager.Data.PomodoroPlans.Add(plan);
            DataManager.SaveData();
        }

        public static List<PomodoroPlanStep> FindMissedSteps()
        {
            DateTime missedBefore = DateTime.Now.AddMinutes(-15);
            bool changed = false;
            List<PomodoroPlanStep> steps = DataManager.Data.PomodoroPlans
                .SelectMany(plan => plan.Steps)
                .Where(step => step.Status is "planned" or "in-progress")
                .Where(step => step.ScheduledAt < missedBefore)
                .OrderBy(step => step.Priority)
                .ThenBy(step => step.ScheduledAt)
                .ToList();

            foreach (PomodoroPlanStep step in steps)
            {
                if (step.Status == "missed") continue;
                step.Status = "missed";
                step.UpdatedAt = DateTime.Now;
                changed = true;
            }

            if (changed) DataManager.SaveData();
            return DataManager.Data.PomodoroPlans
                .SelectMany(plan => plan.Steps)
                .Where(step => step.Status == "missed")
                .OrderBy(step => step.Priority)
                .ThenBy(step => step.ScheduledAt)
                .ToList();
        }

        public static List<PomodoroPlanStep> BuildRecoveryDraft(IEnumerable<PomodoroPlanStep> selected, string reason)
        {
            int preferredHour = Math.Clamp(DataManager.Data.FocusPlan.PreferredStartHour, 8, 22);
            DateTime cursor = DateTime.Today.AddDays(1).AddHours(preferredHour);
            var result = new List<PomodoroPlanStep>();

            foreach (PomodoroPlanStep source in selected.OrderBy(step => step.Priority).ThenBy(step => step.ScheduledAt))
            {
                result.Add(new PomodoroPlanStep
                {
                    Id = source.Id,
                    Title = source.Title,
                    EstimateMinutes = source.EstimateMinutes,
                    PlannedPomodoros = source.PlannedPomodoros,
                    Priority = source.Priority,
                    ScheduledAt = cursor,
                    Status = "planned",
                    MissReason = reason,
                    UpdatedAt = DateTime.Now
                });
                cursor = cursor.AddDays(1);
            }

            return result;
        }

        public static void ConfirmRecovery(IEnumerable<PomodoroPlanStep> recoveryDraft)
        {
            foreach (PomodoroPlanStep proposal in recoveryDraft)
            {
                PomodoroPlanStep? original = DataManager.Data.PomodoroPlans
                    .SelectMany(plan => plan.Steps)
                    .FirstOrDefault(step => step.Id == proposal.Id);
                if (original == null) continue;

                original.ScheduledAt = proposal.ScheduledAt;
                original.Status = "planned";
                original.MissReason = proposal.MissReason;
                original.UpdatedAt = DateTime.Now;

                string dateKey = original.ScheduledAt.ToString("yyyy-MM-dd");
                string line = $"[{original.ScheduledAt:HH:mm}] 🍅 {original.Title} (recovered)";
                string existing = DataManager.Data.Tasks.TryGetValue(dateKey, out string? value) ? value : "";
                DataManager.Data.Tasks[dateKey] = string.IsNullOrWhiteSpace(existing)
                    ? line
                    : existing.TrimEnd() + Environment.NewLine + line;
                DataManager.Data.CloudConfig.ItemUpdatedAt[$"tasks:{dateKey}"] = DateTime.Now;
                AstraReminderScheduler.Schedule("Astra recovered plan", original.Title, original.ScheduledAt, "pomodoro_recovery");
            }

            DataManager.Data.PomodoroManagerConfig.TotalPoints += 20;
            DataManager.SaveData();
        }

        public static PomodoroWeeklyReport BuildWeeklyReport()
        {
            DateTime cutoff = DateTime.Now.AddDays(-7);
            List<PomodoroSession> sessions = DataManager.Data.PomodoroSessions
                .Where(session => session.StartedAt >= cutoff && session.Source == "pomodoro-manager")
                .ToList();
            List<PomodoroSession> completed = sessions.Where(session => session.Completed).ToList();
            List<string> reasons = DataManager.Data.PomodoroPlans
                .SelectMany(plan => plan.Steps)
                .Where(step => !string.IsNullOrWhiteSpace(step.MissReason) && step.UpdatedAt >= cutoff)
                .Select(step => step.MissReason)
                .ToList();

            string bestWindow = completed.Count == 0
                ? "Not enough data yet"
                : completed.GroupBy(session => session.StartedAt.Hour)
                    .OrderByDescending(group => group.Sum(session => session.FocusSeconds))
                    .ThenBy(group => group.Key)
                    .Select(group => $"{group.Key:00}:00–{Math.Min(23, group.Key + 1):00}:00")
                    .First();
            string commonReason = reasons.Count == 0
                ? "No delay reason recorded"
                : reasons.GroupBy(reason => reason).OrderByDescending(group => group.Count()).First().Key;
            int distractionMinutes = (int)Math.Round(sessions.Sum(session => session.DistractionSeconds) / 60d);
            int focusMinutes = (int)Math.Round(sessions.Sum(session => session.FocusSeconds) / 60d);
            double completionRate = sessions.Count == 0 ? 0 : completed.Count / (double)sessions.Count;
            string suggestion = completionRate < .5 && sessions.Count > 1
                ? "Try a 15-minute first session and choose one concrete step before starting."
                : distractionMinutes > Math.Max(5, focusMinutes / 4)
                    ? "Your distraction time is noticeable. Review ambiguous media and add one precise title rule."
                    : sessions.Count >= 3
                        ? $"Protect your {bestWindow} window next week and keep the first task small."
                        : "Complete three sessions this week so Astra can make a stronger recommendation.";

            return new PomodoroWeeklyReport
            {
                SessionsStarted = sessions.Count,
                SessionsCompleted = completed.Count,
                FocusMinutes = focusMinutes,
                DistractionMinutes = distractionMinutes,
                ReturnCount = sessions.Sum(session => session.ReturnCount),
                Points = sessions.Sum(session => session.PointsEarned),
                BestFocusWindow = bestWindow,
                CommonDelayReason = commonReason,
                Suggestion = suggestion
            };
        }

        private static List<(string Title, int Minutes, int Priority)> SelectTemplate(string goal)
        {
            string normalized = RemoveDiacritics(goal).ToLowerInvariant();
            if (ContainsAny(normalized, "study", "learn", "exam", "course", "chapter", "hoc", "on thi", "nghien cuu"))
            {
                return new()
                {
                    ($"Define what success means for: {goal}", 20, 1),
                    ("Collect the minimum study material", 25, 1),
                    ("Split the material into a short checklist", 25, 1),
                    ("Complete the first focused study block", 50, 1),
                    ("Practice retrieval without notes", 50, 2),
                    ("Review mistakes and schedule the next repetition", 30, 2)
                };
            }

            if (ContainsAny(normalized, "write", "essay", "report", "paper", "proposal", "viet", "bao cao", "luan"))
            {
                return new()
                {
                    ($"Clarify the deliverable for: {goal}", 20, 1),
                    ("Gather only the essential sources", 40, 1),
                    ("Create a rough outline", 25, 1),
                    ("Draft the core section without editing", 75, 1),
                    ("Revise for structure and evidence", 45, 2),
                    ("Proofread and submit", 25, 1)
                };
            }

            if (ContainsAny(normalized, "code", "app", "software", "build", "develop", "implement", "fix", "lap trinh", "ung dung"))
            {
                return new()
                {
                    ($"Define the smallest working outcome for: {goal}", 25, 1),
                    ("List constraints and acceptance checks", 25, 1),
                    ("Break the work into independent components", 30, 1),
                    ("Implement the first vertical slice", 75, 1),
                    ("Run the acceptance checks and fix failures", 50, 1),
                    ("Polish, document, and close the loop", 30, 2)
                };
            }

            return new()
            {
                ($"Define 'done' for: {goal}", 20, 1),
                ("Collect the minimum information or materials", 25, 1),
                ("Do the smallest useful first action", 25, 1),
                ("Complete the main work block", 60, 1),
                ("Check the result against the goal", 30, 2),
                ("Finish, file, or schedule the remaining work", 20, 2)
            };
        }

        private static bool ContainsAny(string value, params string[] terms) => terms.Any(value.Contains);

        private static string RemoveDiacritics(string value)
        {
            string normalized = value.Normalize(NormalizationForm.FormD);
            var builder = new StringBuilder(normalized.Length);
            foreach (char character in normalized)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                    builder.Append(character);
            }
            return builder.ToString().Normalize(NormalizationForm.FormC).Replace('đ', 'd').Replace('Đ', 'D');
        }

        private static string ExtractJson(string value)
        {
            int start = value.IndexOf('{');
            int end = value.LastIndexOf('}');
            return start >= 0 && end > start ? value[start..(end + 1)] : value;
        }

        private sealed class AiPlanEnvelope
        {
            public List<AiPlanStep> Steps { get; set; } = new();
        }

        private sealed class AiPlanStep
        {
            public string Title { get; set; } = "";
            [System.Text.Json.Serialization.JsonPropertyName("estimate_minutes")]
            public int EstimateMinutes { get; set; } = 25;
            public int Priority { get; set; } = 2;
        }
    }
}
