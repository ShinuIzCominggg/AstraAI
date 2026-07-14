using System;
using System.Threading.Tasks;
using System.Windows;

namespace AstraCosmeris_
{
    public static class GuidanceManager
    {
        private const string RightClickTopic = "astra-right-click";
        private static SpeechBubble? activeTryBubble;

        public static void StartFirstRunGuidance(MainWindow parent)
        {
            if (!ShouldGuide(RightClickTopic)) return;

            _ = ShowRightClickTryAsync(parent);
        }

        public static void OnAstraContextMenuOpened(MainWindow parent)
        {
            if (ShouldGuide(RightClickTopic))
            {
                SetTopicState(RightClickTopic, "discovered");
                CloseTryBubble();
                parent.ChangeState(PetState.Happy);
                SpeechBubble.ShowAttached(L("guidance.context.praise", "Nice, you found it!"), parent, 2600);
                _ = ShowDelayedBubbleAsync(
                    parent,
                    L("guidance.context.details", "This menu is the quickest way to open Dashboard, Big Chat, Settings, Wardrobe, and Smol Astra."),
                    1700,
                    5200,
                    RightClickTopic);
            }
        }

        public static void OnPomodoroStarted(MainWindow parent)
        {
            if (!ShouldGuide("pomodoro-start")) return;
            SetTopicState("pomodoro-start", "details");
            parent.ChangeState(PetState.Happy);
            SpeechBubble.ShowAttached(L("guidance.pomodoro.details", "During a session, the working Astra, tomato timer, and checklist stay together so your desktop remains focused."), parent, 6500);
        }

        public static void ShowPageHelp(string topic, MainWindow parent, string text)
        {
            SetTopicState(topic, "details");
            parent.ChangeState(PetState.Happy);
            SpeechBubble.ShowAttached(text, parent, 6500);
        }

        public static void CompleteQuest(string questId, MainWindow parent)
        {
            if (string.IsNullOrWhiteSpace(questId)) return;
            if (IsTopicState(questId, "discovered") || IsTopicState(questId, "dismissed")) return;

            SetTopicState(questId, "discovered");
            parent.ChangeState(PetState.Happy);
            SpeechBubble.ShowAttached(L("guidance.discovered", "Got it. Astra will remember that you found this."), parent, 3000);
        }

        private static async Task ShowRightClickTryAsync(MainWindow parent)
        {
            await Task.Delay(1000);
            if (!parent.IsVisible || !ShouldGuide(RightClickTopic)) return;

            CloseTryBubble();
            SetTopicState(RightClickTopic, "trying");
            parent.ChangeState(PetState.Happy);
            activeTryBubble = SpeechBubble.ShowAttached(L("guidance.context.try", "Try right-clicking me."), parent, 0);
        }

        private static async Task ShowDelayedBubbleAsync(MainWindow parent, string text, int delayMs, int durationMs, string? completedTopic = null)
        {
            await Task.Delay(delayMs);
            if (!parent.IsVisible) return;
            parent.ChangeState(PetState.Happy);
            SpeechBubble.ShowAttached(text, parent, durationMs);
            if (!string.IsNullOrWhiteSpace(completedTopic))
                SetTopicState(completedTopic, "details");
        }

        private static bool ShouldGuide(string topic)
        {
            DataManager.NormalizeData();
            if (DataManager.Data.GuidanceConfig.DisableContextualGuides) return false;
            return !IsTopicState(topic, "discovered") && !IsTopicState(topic, "dismissed") && !IsTopicState(topic, "details");
        }

        private static bool IsTopicState(string topic, string state)
        {
            DataManager.NormalizeData();
            return DataManager.Data.GuidanceConfig.TopicStates.TryGetValue(topic, out string? current) &&
                   string.Equals(current, state, StringComparison.OrdinalIgnoreCase);
        }

        private static void SetTopicState(string topic, string state)
        {
            DataManager.NormalizeData();
            DataManager.Data.GuidanceConfig.TopicStates[topic] = state;
            DataManager.Data.GuidanceConfig.TopicUpdatedAt[topic] = DateTime.Now;
            if (topic.Equals(RightClickTopic, StringComparison.OrdinalIgnoreCase) &&
                state.Equals("details", StringComparison.OrdinalIgnoreCase))
            {
                DataManager.MarkTutorialFinished();
            }
            DataManager.SaveData();
        }

        private static void CloseTryBubble()
        {
            activeTryBubble?.CloseBubble(keepState: true);
            activeTryBubble = null;
        }

        private static string L(string key, string fallback) => LanguageManager.T(key, fallback);

        private static bool TryGetMainWindow(Window? owner, out MainWindow parent)
        {
            parent = owner as MainWindow ?? null!;
            if (parent != null) return true;

            foreach (Window window in System.Windows.Application.Current.Windows)
            {
                if (window is MainWindow main)
                {
                    parent = main;
                    return true;
                }
            }

            parent = null!;
            return false;
        }
    }
}
