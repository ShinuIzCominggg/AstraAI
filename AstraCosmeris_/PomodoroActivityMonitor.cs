using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace AstraCosmeris_
{
    public sealed class PomodoroActivitySnapshot
    {
        public string ProcessName { get; init; } = "";
        public string WindowTitle { get; init; } = "";
        public string ActivityKey { get; init; } = "";
        public string Classification { get; init; } = "neutral";
        public bool IsMedia { get; init; }
        public bool NeedsReview => Classification.Equals("review", StringComparison.OrdinalIgnoreCase);
        public string DisplayName => string.IsNullOrWhiteSpace(WindowTitle)
            ? ProcessName
            : $"{WindowTitle} · {ProcessName}";
    }

    public static class PomodoroActivityMonitor
    {
        public const string Focus = "focus";
        public const string FocusAudio = "focus-audio";
        public const string Neutral = "neutral";
        public const string Distracting = "distracting";
        public const string Review = "review";

        private static readonly string[] FocusProcesses =
        {
            "devenv", "code", "rider64", "idea64", "pycharm64", "webstorm64",
            "winword", "excel", "powerpnt", "onenote", "notepad", "notepad++",
            "obsidian", "acrord32", "sumatrapdf", "explorer"
        };

        private static readonly string[] MediaMarkers =
        {
            "youtube", "spotify", "soundcloud", "deezer", "tidal", "music.youtube",
            "musicbee", "foobar", "vlc", "media player", "apple music"
        };

        private static readonly string[] DistractingMarkers =
        {
            "youtube shorts", " shorts ", "tiktok", "instagram", "facebook", "reddit",
            "netflix", "twitch", "gaming", "gameplay", "funny moments", "meme",
            "reaction video", "music video", "trailer", "episode "
        };

        private static readonly string[] SocialMarkers =
        {
            "tiktok", "instagram", "facebook", "reddit", "twitter", "x.com", "discord"
        };

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        public static PomodoroActivitySnapshot Capture()
        {
            try
            {
                IntPtr handle = GetForegroundWindow();
                if (handle == IntPtr.Zero) return Empty();

                var titleBuilder = new StringBuilder(512);
                GetWindowText(handle, titleBuilder, titleBuilder.Capacity);
                GetWindowThreadProcessId(handle, out uint processId);

                using Process process = Process.GetProcessById((int)processId);
                string processName = process.ProcessName?.Trim() ?? "";
                string title = titleBuilder.ToString().Trim();
                string combined = $"{processName} {title}".ToLowerInvariant();
                bool isMedia = MediaMarkers.Any(combined.Contains);
                string classification = Classify(processName, title, isMedia);

                return new PomodoroActivitySnapshot
                {
                    ProcessName = processName,
                    WindowTitle = title,
                    ActivityKey = BuildActivityKey(processName, title),
                    Classification = classification,
                    IsMedia = isMedia
                };
            }
            catch
            {
                return Empty();
            }
        }

        public static PomodoroActivityRule CreateRule(PomodoroActivitySnapshot snapshot, string classification)
        {
            string titlePattern = CleanTitlePattern(snapshot.WindowTitle);
            var rule = new PomodoroActivityRule
            {
                MatchType = string.IsNullOrWhiteSpace(titlePattern) ? "process" : "title",
                Pattern = string.IsNullOrWhiteSpace(titlePattern) ? snapshot.ProcessName : titlePattern,
                Classification = NormalizeClassification(classification),
                UpdatedAt = DateTime.Now
            };

            PomodoroActivityRule? existing = DataManager.Data.PomodoroActivityRules.FirstOrDefault(item =>
                item.MatchType.Equals(rule.MatchType, StringComparison.OrdinalIgnoreCase) &&
                item.Pattern.Equals(rule.Pattern, StringComparison.OrdinalIgnoreCase));
            if (existing == null)
                DataManager.Data.PomodoroActivityRules.Add(rule);
            else
            {
                existing.Classification = rule.Classification;
                existing.UpdatedAt = DateTime.Now;
                rule = existing;
            }

            DataManager.SaveData();
            return rule;
        }

        private static string Classify(string processName, string title, bool isMedia)
        {
            string process = processName.ToLowerInvariant();
            string combined = $"{processName} {title}".ToLowerInvariant();

            PomodoroActivityRule? titleRule = DataManager.Data.PomodoroActivityRules
                .Where(rule => rule.MatchType.Equals("title", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(rule.Pattern))
                .OrderByDescending(rule => rule.Pattern.Length)
                .FirstOrDefault(rule => combined.Contains(rule.Pattern, StringComparison.OrdinalIgnoreCase));
            if (titleRule != null) return NormalizeClassification(titleRule.Classification);

            PomodoroActivityRule? processRule = DataManager.Data.PomodoroActivityRules
                .LastOrDefault(rule => rule.MatchType.Equals("process", StringComparison.OrdinalIgnoreCase) &&
                                       process.Equals(rule.Pattern, StringComparison.OrdinalIgnoreCase));
            if (processRule != null) return NormalizeClassification(processRule.Classification);

            if (process.Equals(Process.GetCurrentProcess().ProcessName, StringComparison.OrdinalIgnoreCase))
                return Neutral;

            if (DataManager.Data.PomodoroManagerConfig.FocusAudioKeywords.Any(keyword =>
                    !string.IsNullOrWhiteSpace(keyword) && combined.Contains(keyword.Trim(), StringComparison.OrdinalIgnoreCase)))
                return FocusAudio;

            if (DistractingMarkers.Any(combined.Contains) || SocialMarkers.Any(combined.Contains))
                return Distracting;

            if (isMedia)
                return Review;

            if (FocusProcesses.Any(item => process.Equals(item, StringComparison.OrdinalIgnoreCase)))
                return Focus;

            return Neutral;
        }

        private static string BuildActivityKey(string processName, string title)
        {
            string clean = CleanTitlePattern(title);
            return string.IsNullOrWhiteSpace(clean)
                ? processName.ToLowerInvariant()
                : $"{processName.ToLowerInvariant()}|{clean.ToLowerInvariant()}";
        }

        private static string CleanTitlePattern(string title)
        {
            if (string.IsNullOrWhiteSpace(title)) return "";
            string clean = title;
            string[] suffixes = { " - Google Chrome", " — Mozilla Firefox", " - Microsoft Edge", " - Opera", " - Brave" };
            foreach (string suffix in suffixes)
            {
                if (clean.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    clean = clean[..^suffix.Length];
            }

            clean = clean.Trim();
            return clean.Length > 120 ? clean[..120] : clean;
        }

        private static string NormalizeClassification(string? classification)
        {
            return classification?.Trim().ToLowerInvariant() switch
            {
                Focus => Focus,
                FocusAudio => FocusAudio,
                Distracting => Distracting,
                Review => Review,
                _ => Neutral
            };
        }

        private static PomodoroActivitySnapshot Empty() => new()
        {
            ProcessName = "Unknown",
            ActivityKey = "unknown",
            Classification = Neutral
        };
    }
}
