using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AstraCosmeris_
{
    public class AstraEvent
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Title { get; set; } = "";
        public DateTime Date { get; set; }
        public string Type { get; set; } = "Khác";
        public string Location { get; set; } = "";
        public string Repeat { get; set; } = "Không lặp";
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }

    public class DailyStat
    {
        public int DashboardOpens { get; set; } = 0;
        public int NotesCreated { get; set; } = 0;
        public int PomodorosCompleted { get; set; } = 0;
        public int PomodorosStarted { get; set; } = 0;
        public double ScreenTimeMinutes { get; set; } = 0;
        public int TasksCompleted { get; set; } = 0;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }

    public class NotificationConfig
    {
        public bool EnableSound { get; set; } = true;
        public int DurationSeconds { get; set; } = 5;
    }

    public class AgentConfig
    {
        public bool SpawnTomatoForChatTimers { get; set; } = true;
        public bool AllowFileRead { get; set; } = true;
        public bool AllowFileWrite { get; set; } = true;
        public bool AskBeforeFileWrite { get; set; } = true;
        public bool CreateFileBackups { get; set; } = true;
        public bool AllowCommandRun { get; set; } = true;
        public bool AskBeforeCommands { get; set; } = true;
        public bool AskBeforeProjectBuild { get; set; } = true;
        public bool EnableScheduledNotifications { get; set; } = true;
        public int ReminderLeadMinutes { get; set; } = 15;
        public bool AllowExternalServiceFallback { get; set; } = false;
        public string BigChatBackgroundPath { get; set; } = "";
        public bool BigChatBackgroundAppliesToBothSides { get; set; } = false;
    }

    public class AstraChatMessage
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Role { get; set; } = "assistant";
        public string Content { get; set; } = "";
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public string Source { get; set; } = "chat";
    }

    public class AstraChatThread
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Title { get; set; } = "Astra Chat";
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
        public List<AstraChatMessage> Messages { get; set; } = new();
    }

    public class AstraUserProfile
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string DisplayName { get; set; } = "User";
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime LastActiveAt { get; set; } = DateTime.Now;
    }

    public class AgentJobRecord
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Type { get; set; } = "";
        public string Summary { get; set; } = "";
        public string Status { get; set; } = "";
        public string Target { get; set; } = "";
        public string Details { get; set; } = "";
        public DateTime RequestedAt { get; set; } = DateTime.Now;
        public DateTime? CompletedAt { get; set; }
    }

    public class FileEditSnapshot
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string OriginalPath { get; set; } = "";
        public string BackupPath { get; set; } = "";
        public string Action { get; set; } = "";
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }

    public class PomodoroSession
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Title { get; set; } = "Pomodoro";
        public string Source { get; set; } = "manual";
        public int PlannedMinutes { get; set; } = 25;
        public DateTime StartedAt { get; set; } = DateTime.Now;
        public DateTime? EndedAt { get; set; }
        public bool Completed { get; set; }
        public string PlanStepId { get; set; } = "";
        public int BreakMinutes { get; set; } = 5;
        public int InterruptedCount { get; set; }
        public int ReturnCount { get; set; }
        public int FocusSeconds { get; set; }
        public int NeutralSeconds { get; set; }
        public int DistractionSeconds { get; set; }
        public int PointsEarned { get; set; }
        public string AbandonReason { get; set; } = "";
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }

    public class PomodoroPlanStep
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Title { get; set; } = "";
        public int EstimateMinutes { get; set; } = 25;
        public int PlannedPomodoros { get; set; } = 1;
        public int Priority { get; set; } = 2;
        public DateTime ScheduledAt { get; set; } = DateTime.Today.AddHours(20);
        public string Status { get; set; } = "planned";
        public string MissReason { get; set; } = "";
        public DateTime? CompletedAt { get; set; }
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }

    public class PomodoroGoalPlan
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Goal { get; set; } = "";
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime TargetDate { get; set; } = DateTime.Today.AddDays(7);
        public string Status { get; set; } = "active";
        public List<PomodoroPlanStep> Steps { get; set; } = new();
    }

    public class PomodoroActivityRule
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string MatchType { get; set; } = "title";
        public string Pattern { get; set; } = "";
        public string Classification { get; set; } = "neutral";
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }

    public class PomodoroActivityRecord
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string SessionId { get; set; } = "";
        public string ProcessName { get; set; } = "";
        public string WindowTitle { get; set; } = "";
        public string ActivityKey { get; set; } = "";
        public string Classification { get; set; } = "neutral";
        public int Seconds { get; set; }
        public bool IsMedia { get; set; }
        public DateTime DetectedAt { get; set; } = DateTime.Now;
    }

    public class PomodoroManagerConfig
    {
        public int WorkMinutes { get; set; } = 25;
        public int BreakMinutes { get; set; } = 5;
        public bool LowResourceMode { get; set; } = true;
        public bool MonitorActivities { get; set; } = true;
        public DateTime MinimalFocusUntil { get; set; } = DateTime.MinValue;
        public int TotalPoints { get; set; }
        public List<string> FocusAudioKeywords { get; set; } = new()
        {
            "lofi", "lo-fi", "white noise", "brown noise", "pink noise", "ambient",
            "study music", "focus music", "deep focus", "rain sounds", "classical"
        };
    }

    public class CloudConfig
    {
        public string SupabaseUrl { get; set; } = "";
        public string ProtectedAnonKey { get; set; } = "";
        public string ProtectedAccessToken { get; set; } = "";
        public string ProtectedRefreshToken { get; set; } = "";
        public string UserId { get; set; } = "";
        public string Email { get; set; } = "";
        public DateTime? AccessTokenExpiresAt { get; set; }
        public DateTime? LastSyncAt { get; set; }
        public string LastSyncStatus { get; set; } = "";
        public string LastSyncError { get; set; } = "";
        public Dictionary<string, DateTime> ItemUpdatedAt { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, bool> ItemDeleted { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> TaskLineIds { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        [JsonIgnore]
        public bool IsSignedIn =>
            !string.IsNullOrWhiteSpace(UserId) &&
            !string.IsNullOrWhiteSpace(ProtectedAccessToken);

        public string GetAnonKey() => SecretProtector.Unprotect(ProtectedAnonKey);
        public string GetAccessToken() => SecretProtector.Unprotect(ProtectedAccessToken);
        public string GetRefreshToken() => SecretProtector.Unprotect(ProtectedRefreshToken);

        public void SetAnonKey(string value) =>
            ProtectedAnonKey = string.IsNullOrWhiteSpace(value) ? "" : SecretProtector.Protect(value.Trim());

        public void SetAccessToken(string value) =>
            ProtectedAccessToken = string.IsNullOrWhiteSpace(value) ? "" : SecretProtector.Protect(value.Trim());

        public void SetRefreshToken(string value) =>
            ProtectedRefreshToken = string.IsNullOrWhiteSpace(value) ? "" : SecretProtector.Protect(value.Trim());

        public void ClearSession()
        {
            ProtectedAccessToken = "";
            ProtectedRefreshToken = "";
            UserId = "";
            Email = "";
            AccessTokenExpiresAt = null;
        }
    }

    public class GuidanceConfig
    {
        public bool DisableContextualGuides { get; set; }
        public Dictionary<string, string> TopicStates { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, DateTime> TopicUpdatedAt { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public class FocusPlan
    {
        public DateTime GeneratedAt { get; set; } = DateTime.MinValue;
        public string Summary { get; set; } = "";
        public int PreferredStartHour { get; set; } = 20;
        public int PreferredEndHour { get; set; } = 22;
        public int SuggestedWorkMinutes { get; set; } = 25;
        public int SuggestedBreakMinutes { get; set; } = 5;
        public List<string> WeekdayHints { get; set; } = new();
    }

    public class AstraScheduledNotification
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Title { get; set; } = "";
        public string Message { get; set; } = "";
        public string Source { get; set; } = "";
        public string SchedulerTaskName { get; set; } = "";
        public DateTime DueAt { get; set; }
        public DateTime NotifyAt { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? ShownAt { get; set; }
        public string Status { get; set; } = "pending";
        public string Details { get; set; } = "";
    }

    public class SmolAstraConfig
    {
        public int PhysicsMode { get; set; } = 0;
        public double Speed { get; set; } = 1.0;
        public double Acceleration { get; set; } = 0.0;
        public double MomentumBoost { get; set; } = 0.0;
        public double BoostDurationSeconds { get; set; } = 3.0;
        public double Size { get; set; } = 120.0;
    }

    public class UiConfig
    {
        public string DashboardDesign { get; set; } = "Modern";
        public bool EnableChangingAstraClothes { get; set; }
        public string WardrobeDesign { get; set; } = "Modern";
        public string SettingsDesign { get; set; } = "Modern";
        public string LanguageCode { get; set; } = "en";
    }

    public class AstraDatabase
    {
        public ObservableCollection<Dictionary<string, string>> History { get; set; } = new();
        public Dictionary<string, string> Facts { get; set; } = new();

        [JsonIgnore]
        public string ApiKey { get; set; } = "";

        [JsonIgnore]
        public Dictionary<string, string> ApiKeysByProvider { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        public string ProtectedApiKey { get; set; } = "";
        public Dictionary<string, string> ProtectedApiKeysByProvider { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public string ApiProvider { get; set; } = "Groq";
        public string ApiModel { get; set; } = "";
        public Dictionary<string, string> ApiModelsByProvider { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        public string SelectedPersona { get; set; } = "Helpful";
        public string SystemPrompt { get; set; } = "Bạn là Astra, một trợ lý ảo mang tính cách của một cô gái nhút nhát, hướng nội nhưng vô cùng dịu dàng...";

        public string CurrentOutfit { get; set; } = "Default";

        public string CurrentUserId { get; set; } = "";
        public string CurrentChatThreadId { get; set; } = "";
        public List<AstraUserProfile> UserProfiles { get; set; } = new();
        public List<AstraChatThread> ChatThreads { get; set; } = new();
        public Dictionary<string, string> Tasks { get; set; } = new();
        public List<AstraEvent> Events { get; set; } = new();
        public Dictionary<string, DailyStat> Stats { get; set; } = new();
        public List<AgentJobRecord> AgentJobs { get; set; } = new();
        public List<FileEditSnapshot> FileEditSnapshots { get; set; } = new();
        public List<PomodoroSession> PomodoroSessions { get; set; } = new();
        public List<PomodoroGoalPlan> PomodoroPlans { get; set; } = new();
        public List<PomodoroActivityRule> PomodoroActivityRules { get; set; } = new();
        public List<PomodoroActivityRecord> PomodoroActivityRecords { get; set; } = new();
        public PomodoroManagerConfig PomodoroManagerConfig { get; set; } = new();
        public List<AstraScheduledNotification> ScheduledNotifications { get; set; } = new();
        public FocusPlan FocusPlan { get; set; } = new FocusPlan();
        public string LastOpenedDate { get; set; } = "";
        public string LocalUserName { get; set; } = "";
        public bool HasCompletedOnboarding { get; set; }

        public NotificationConfig NotiConfig { get; set; } = new NotificationConfig();
        public AgentConfig AgentConfig { get; set; } = new AgentConfig();
        public SmolAstraConfig SmolConfig { get; set; } = new SmolAstraConfig();
        public UiConfig UiConfig { get; set; } = new UiConfig();
        public CloudConfig CloudConfig { get; set; } = new CloudConfig();
        public GuidanceConfig GuidanceConfig { get; set; } = new GuidanceConfig();
    }

    public class AstraModelPreset
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public string Badge { get; init; } = "";
        public string Note { get; init; } = "";
        public bool IsCustom { get; init; }
        public string DisplayText => IsCustom
            ? "Custom - write a model id by hand"
            : $"{Name} ({Id}) - {Badge}: {Note}";

        public override string ToString() => DisplayText;
    }

    public static class DataManager
    {
        public const string OnboardingMemoryKey = "HasFinishedOnboarding";
        public const string TutorialMemoryKey = "HasFinishedTutorial";
        public const string UserNameMemoryKey = "memory:profile:name";
        private const string LifecycleMemoryMigrationKey = "__LifecycleMemoryMigrationV1";
        private static readonly object FileLock = new();
        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        public static readonly string AppDataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AstraCosmeris");

        private static readonly string DbFile = GetDataFilePath("astra_database.json");

        public static AstraDatabase Data { get; set; } = new AstraDatabase();
        public static bool HasSavedDatabase { get; private set; }

        public static string GetDataFilePath(string fileName)
        {
            EnsureDataDirectory();
            return Path.Combine(AppDataDirectory, Path.GetFileName(fileName));
        }

        public static string GetDefaultModelForProvider(string? provider)
        {
            return GetModelPresetsForProvider(provider).FirstOrDefault(p => !p.IsCustom)?.Id ?? "";
        }

        public static List<AstraModelPreset> GetModelPresetsForProvider(string? provider)
        {
            string normalizedProvider = NormalizeProviderName(provider);
            List<AstraModelPreset> presets = normalizedProvider switch
            {
                "OpenAI" => new()
                {
                    Preset("gpt-5.4-mini", "GPT-5.4 Mini", "Recommended", "strong everyday brain, cheaper and faster than the flagship"),
                    Preset("gpt-5.5", "GPT-5.5", "Smartest", "frontier reasoning and coding when answer quality matters most"),
                    Preset("gpt-5.4", "GPT-5.4", "Balanced+", "near-flagship capability with a lower bill than GPT-5.5"),
                    Preset("gpt-5.4-nano", "GPT-5.4 Nano", "Fastest", "trades some brain cells for quick, low-cost replies")
                },
                "Gemini" => new()
                {
                    Preset("gemini-2.5-flash", "Gemini 2.5 Flash", "Recommended", "best price-performance for quick multimodal chat"),
                    Preset("gemini-2.5-pro", "Gemini 2.5 Pro", "Smartest", "deeper reasoning and coding, slower and pricier"),
                    Preset("gemini-2.5-flash-lite", "Gemini 2.5 Flash-Lite", "Fastest", "budget tiny sparkle for high-volume casual replies"),
                    Preset("gemini-flash-latest", "Gemini Flash Latest", "Fresh alias", "tracks the newest Flash release automatically"),
                    Preset("gemini-pro-latest", "Gemini Pro Latest", "Fresh alias", "tracks the newest Pro release automatically")
                },
                "Claude" => new()
                {
                    Preset("claude-sonnet-5", "Claude Sonnet 5", "Recommended", "current Sonnet-class workhorse for agents and writing"),
                    Preset("claude-opus-4-8", "Claude Opus 4.8", "Smartest", "complex agentic coding and enterprise-grade reasoning"),
                    Preset("claude-haiku-4-5-20251001", "Claude Haiku 4.5", "Fastest", "lighter and cheaper, best for simple conversation"),
                    Preset("claude-sonnet-4-6", "Claude Sonnet 4.6", "Stable", "older but still capable fallback if Sonnet 5 is unavailable")
                },
                "Ollama" => new()
                {
                    Preset("qwen3.6", "Qwen3.6", "Recommended", "fresh local agentic/coding model if your machine can carry it"),
                    Preset("gemma4", "Gemma 4", "Smart local", "new multimodal-friendly local family with reasoning/tooling focus"),
                    Preset("deepseek-r1", "DeepSeek-R1", "Reasoning", "local thinking model for math, code, and logic"),
                    Preset("llama3.3", "Llama 3.3", "Stable", "popular reliable local generalist"),
                    Preset("llama3.2-vision", "Llama 3.2 Vision", "Vision", "local image understanding when installed")
                },
                "OpenRouter" => new()
                {
                    Preset("~openai/gpt-latest", "OpenAI Latest Alias", "Freshest", "OpenRouter keeps this pointed at the newest OpenAI flagship"),
                    Preset("openai/gpt-5.5", "OpenAI GPT-5.5", "Smartest", "frontier multimodal reasoning through OpenRouter"),
                    Preset("anthropic/claude-sonnet-5", "Claude Sonnet 5", "Balanced", "excellent agentic/code model at a saner price"),
                    Preset("google/gemini-3.5-flash", "Gemini 3.5 Flash", "Fast multimodal", "strong speed/cost tradeoff"),
                    Preset("openrouter/free", "OpenRouter Free Router", "Free", "lets OpenRouter pick an available free model")
                },
                "Mistral" => new()
                {
                    Preset("mistral-medium-2604", "Mistral Medium 3.5", "Recommended", "frontier-class multimodal model for agents and coding"),
                    Preset("mistral-small-2603", "Mistral Small 4", "Economical", "efficient hybrid instruct/reasoning/coding model"),
                    Preset("mistral-large-2512", "Mistral Large 3", "Smart", "larger general-purpose model when depth matters"),
                    Preset("devstral-2512", "Devstral 2", "Coding", "software engineering specialist")
                },
                "DeepSeek" => new()
                {
                    Preset("deepseek-v4-flash", "DeepSeek V4 Flash", "Recommended", "cheap, very long context, supports thinking/non-thinking"),
                    Preset("deepseek-v4-pro", "DeepSeek V4 Pro", "Smartest", "more capability for hard reasoning at higher cost")
                },
                "xAI" => new()
                {
                    Preset("grok-4.3", "Grok 4.3", "Recommended", "xAI's current chat flagship, smart and fast"),
                    Preset("grok-build-0.1", "Grok Build", "Coding", "early-access coding model for agentic engineering")
                },
                _ => new()
                {
                    Preset("llama-3.3-70b-versatile", "Llama 3.3 70B", "Recommended", "Groq's reliable high-speed generalist"),
                    Preset("openai/gpt-oss-120b", "GPT-OSS 120B", "Smart", "open-weight reasoning on Groq's fast inference"),
                    Preset("groq/compound-mini", "Groq Compound Mini", "Fast tools", "quick tool-aware system for lightweight requests"),
                    Preset("groq/compound", "Groq Compound", "Agentic", "larger tool-aware Groq system"),
                    Preset("meta-llama/llama-4-scout-17b-16e-instruct", "Llama 4 Scout", "Vision", "multimodal option when available")
                }
            };

            presets.Add(new AstraModelPreset { IsCustom = true });
            return presets;
        }

        public static string NormalizeProviderName(string? provider)
        {
            string clean = (provider ?? "").Trim();
            return clean switch
            {
                "OpenAI" => "OpenAI",
                "Gemini" => "Gemini",
                "Claude" => "Claude",
                "Ollama" => "Ollama",
                "OpenRouter" => "OpenRouter",
                "Mistral" => "Mistral",
                "DeepSeek" => "DeepSeek",
                "xAI" => "xAI",
                _ => "Groq"
            };
        }

        public static void ResetSettingsKeepUserData()
        {
            NormalizeData();
            Data.ApiProvider = "Groq";
            Data.ApiModel = GetDefaultModelForProvider(Data.ApiProvider);
            Data.ApiModelsByProvider[Data.ApiProvider] = Data.ApiModel;
            Data.ApiKey = Data.ApiKeysByProvider.TryGetValue(Data.ApiProvider, out string? groqKey) ? groqKey : "";
            Data.SelectedPersona = "Helpful";
            Data.SystemPrompt = "";
            Data.CurrentOutfit = "Default";
            Data.NotiConfig = new NotificationConfig();
            Data.AgentConfig = new AgentConfig();
            Data.SmolConfig = new SmolAstraConfig();
            Data.UiConfig = new UiConfig();
        }

        public static void ResetEverythingForFirstRun()
        {
            try
            {
                if (Directory.Exists(AppDataDirectory))
                    Directory.Delete(AppDataDirectory, recursive: true);
            }
            catch { }

            EnsureDataDirectory();
            Data = new AstraDatabase();
            HasSavedDatabase = false;
        }

        private static AstraModelPreset Preset(string id, string name, string badge, string note)
        {
            return new AstraModelPreset
            {
                Id = id,
                Name = name,
                Badge = badge,
                Note = note
            };
        }

        public static string GetExistingDataFilePath(string fileName)
        {
            string targetPath = GetDataFilePath(fileName);
            string legacyPath = GetLegacyDataFilePath(fileName);

            if (!File.Exists(targetPath) && File.Exists(legacyPath))
            {
                try { File.Copy(legacyPath, targetPath, overwrite: false); }
                catch { }
            }

            return targetPath;
        }

        public static void LoadData()
        {
            EnsureDataDirectory();

            string legacyDbFile = GetLegacyDataFilePath("astra_database.json");
            bool loadedLegacyFile = false;
            bool needsSave = false;
            string? json = null;

            if (File.Exists(DbFile))
            {
                json = File.ReadAllText(DbFile);
                HasSavedDatabase = true;
            }
            else if (File.Exists(legacyDbFile))
            {
                json = File.ReadAllText(legacyDbFile);
                loadedLegacyFile = true;
                HasSavedDatabase = true;
            }

            if (json != null)
            {
                try
                {
                    Data = JsonSerializer.Deserialize<AstraDatabase>(json) ?? new AstraDatabase();
                    NormalizeData();
                    needsSave = HydrateApiKey(json) || loadedLegacyFile;
                }
                catch { Data = new AstraDatabase(); }
            }
            else
            {
                NormalizeData();
            }

            if (ImportLegacyTasks()) needsSave = true;
            if (ImportLegacySmolSettings()) needsSave = true;
            NormalizeData();
            if (SynchronizeUserNameMemory()) needsSave = true;
            if (needsSave && HasSavedDatabase) SaveData();
        }

        public static void SaveData()
        {
            lock (FileLock)
            {
                try
                {
                    EnsureDataDirectory();
                    NormalizeData();
                    TrimRuntimeData();

                    SyncActiveProviderSettings();
                    Data.ProtectedApiKey = SecretProtector.Protect(Data.ApiKey);
                    Data.ProtectedApiKeysByProvider = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var key in Data.ApiKeysByProvider)
                    {
                        string provider = NormalizeProviderName(key.Key);
                        string value = key.Value?.Trim() ?? "";
                        if (!string.IsNullOrWhiteSpace(value))
                            Data.ProtectedApiKeysByProvider[provider] = SecretProtector.Protect(value);
                    }

                    string tempFile = DbFile + ".tmp";
                    File.WriteAllText(tempFile, JsonSerializer.Serialize(Data, JsonOptions));
                    File.Move(tempFile, DbFile, overwrite: true);
                    HasSavedDatabase = true;
                }
                catch { }
            }
        }

        public static void AddFact(string key, string value)
        {
            Data.Facts[key] = value;
            SaveData();
        }

        public static void SetUserName(string? name, bool save = true)
        {
            NormalizeData();
            string normalizedName = NormalizeUserName(name);
            if (string.IsNullOrWhiteSpace(normalizedName))
            {
                ClearUserName(save);
                return;
            }

            ApplyUserName(normalizedName);
            Data.Facts[UserNameMemoryKey] = normalizedName;
            if (save)
                SaveData();
        }

        public static bool UpdateMemory(string key, string? value)
        {
            string normalizedValue = (value ?? "").Trim();
            if (string.IsNullOrWhiteSpace(key) ||
                string.IsNullOrWhiteSpace(normalizedValue) ||
                key == OnboardingMemoryKey ||
                key == TutorialMemoryKey)
            {
                return false;
            }

            if (key == UserNameMemoryKey)
                SetUserName(normalizedValue);
            else
            {
                Data.Facts[key] = normalizedValue;
                SaveData();
            }

            return true;
        }

        public static void RemoveMemory(string key)
        {
            if (key == OnboardingMemoryKey)
                SetOnboardingFinished(false);
            else if (key == TutorialMemoryKey)
                ResetTutorialMemory();
            else if (key == UserNameMemoryKey)
                ClearUserName(save: false);
            else
                Data.Facts.Remove(key);

            SaveData();
        }

        public static bool HasFinishedOnboarding => Data.Facts.ContainsKey(OnboardingMemoryKey);

        public static void SetOnboardingFinished(bool finished)
        {
            if (finished)
                Data.Facts[OnboardingMemoryKey] = "Astra has completed first-run onboarding with this user.";
            else
                Data.Facts.Remove(OnboardingMemoryKey);

            Data.HasCompletedOnboarding = false;
        }

        public static void ResetTutorialMemory()
        {
            Data.Facts.Remove(TutorialMemoryKey);
            Data.GuidanceConfig.TopicStates.Clear();
            Data.GuidanceConfig.TopicUpdatedAt.Clear();
        }

        public static void MarkTutorialFinished()
        {
            Data.Facts[TutorialMemoryKey] = "Astra has completed the introductory contextual tutorial with this user.";
        }

        public static void AddChatMessage(string role, string content, string source = "chat", bool save = true)
        {
            NormalizeData();
            if (string.Equals(role, "user", StringComparison.OrdinalIgnoreCase))
                TryRememberImportantUserFact(content);
            AstraChatThread thread = EnsureCurrentChatThread();

            var message = new AstraChatMessage
            {
                Role = string.IsNullOrWhiteSpace(role) ? "assistant" : role,
                Content = content ?? "",
                Source = string.IsNullOrWhiteSpace(source) ? "chat" : source,
                CreatedAt = DateTime.Now
            };

            thread.Messages.Add(message);
            thread.UpdatedAt = message.CreatedAt;
            if (thread.Messages.Count == 1 || thread.Title == "Astra Chat")
                thread.Title = BuildThreadTitle(message.Content);

            Data.History.Add(new Dictionary<string, string>
            {
                { "role", message.Role },
                { "content", message.Content }
            });

            while (thread.Messages.Count > 1000)
                thread.Messages.RemoveAt(0);

            while (Data.History.Count > 160)
                Data.History.RemoveAt(0);

            if (save) SaveData();
        }

        private static void TryRememberImportantUserFact(string? content)
        {
            string text = (content ?? "").Trim();
            if (text.Length < 4 || text.Length > 500)
                return;

            (string Pattern, string Label, bool IsUserName)[] patterns =
            {
                (@"(?i)^\s*(?:please\s+)?remember\s+(?:that\s+)?(.+)$", "Remembered detail", false),
                (@"(?i)^\s*(?:hãy\s+)?nhớ\s+(?:rằng|là)?\s*(.+)$", "Điều cần nhớ", false),
                (@"(?i)^\s*(?:my name is|(?:please\s+)?call me)\s+(.+)$", "Name", true),
                (@"(?i)^\s*(?:(?:tên (?:tôi|tớ|mình)|mình tên) là|(?:hãy\s+)?gọi (?:tôi|tớ|mình) là)\s+(.+)$", "Tên", true),
                (@"(?i)^\s*my birthday is\s+(.+)$", "Birthday", false),
                (@"(?i)^\s*sinh nhật (?:của )?(?:tôi|tớ|mình) (?:là|vào)\s+(.+)$", "Sinh nhật", false),
                (@"(?i)^\s*i (?:prefer|like|love|dislike|hate)\s+(.+)$", "Preference", false),
                (@"(?i)^\s*(?:tôi|tớ|mình) (?:thích|rất thích|không thích|ghét|ưu tiên)\s+(.+)$", "Sở thích", false)
            };

            foreach ((string pattern, string label, bool isUserName) in patterns)
            {
                Match match = Regex.Match(text, pattern, RegexOptions.CultureInvariant);
                if (!match.Success)
                    continue;

                string value = match.Groups[1].Value.Trim().TrimEnd('.', '!', '?');
                if (value.Length < 2)
                    return;

                if (isUserName)
                {
                    SetUserName(value, save: false);
                    return;
                }

                bool alreadyStored = Data.Facts.Any(item =>
                    item.Key.StartsWith("memory:auto:", StringComparison.OrdinalIgnoreCase) &&
                    item.Value.EndsWith(value, StringComparison.OrdinalIgnoreCase));
                if (alreadyStored)
                    return;

                Data.Facts[$"memory:auto:{Guid.NewGuid():N}"] = $"{label}: {value}";
                return;
            }
        }

        private static string NormalizeUserName(string? name)
        {
            string normalized = (name ?? "").Trim();
            return normalized.Length <= 80 ? normalized : normalized[..80].TrimEnd();
        }

        private static void ApplyUserName(string name)
        {
            Data.LocalUserName = name;
            AstraUserProfile profile = Data.UserProfiles.First(user => user.Id == Data.CurrentUserId);
            profile.DisplayName = name;
            profile.LastActiveAt = DateTime.Now;
        }

        private static void ClearUserName(bool save)
        {
            NormalizeData();
            Data.Facts.Remove(UserNameMemoryKey);
            Data.LocalUserName = "";
            AstraUserProfile profile = Data.UserProfiles.First(user => user.Id == Data.CurrentUserId);
            profile.DisplayName = "User";
            profile.LastActiveAt = DateTime.Now;
            if (save)
                SaveData();
        }

        private static bool SynchronizeUserNameMemory()
        {
            string factName = Data.Facts.TryGetValue(UserNameMemoryKey, out string? savedName)
                ? NormalizeUserName(savedName)
                : "";
            AstraUserProfile profile = Data.UserProfiles.First(user => user.Id == Data.CurrentUserId);
            string profileName = profile.DisplayName.Equals("User", StringComparison.OrdinalIgnoreCase)
                ? ""
                : NormalizeUserName(profile.DisplayName);
            string resolvedName = !string.IsNullOrWhiteSpace(factName)
                ? factName
                : !string.IsNullOrWhiteSpace(Data.LocalUserName)
                    ? NormalizeUserName(Data.LocalUserName)
                    : profileName;

            if (string.IsNullOrWhiteSpace(resolvedName))
                return Data.Facts.Remove(UserNameMemoryKey);

            bool changed = !Data.Facts.TryGetValue(UserNameMemoryKey, out string? currentFact) ||
                           !string.Equals(currentFact, resolvedName, StringComparison.Ordinal) ||
                           !string.Equals(Data.LocalUserName, resolvedName, StringComparison.Ordinal) ||
                           !string.Equals(profile.DisplayName, resolvedName, StringComparison.Ordinal);
            Data.Facts[UserNameMemoryKey] = resolvedName;
            Data.LocalUserName = resolvedName;
            profile.DisplayName = resolvedName;
            return changed;
        }

        public static AstraChatThread CreateChatThread(string title = "Astra Chat")
        {
            NormalizeData();
            var thread = new AstraChatThread
            {
                Title = string.IsNullOrWhiteSpace(title) ? "Astra Chat" : title.Trim(),
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };

            Data.ChatThreads.Add(thread);
            Data.CurrentChatThreadId = thread.Id;
            RebuildHistoryFromCurrentThread();
            SaveData();
            return thread;
        }

        public static bool SwitchChatThread(string threadId)
        {
            NormalizeData();
            AstraChatThread? thread = Data.ChatThreads.FirstOrDefault(t => t.Id.Equals(threadId, StringComparison.OrdinalIgnoreCase));
            if (thread == null) return false;

            Data.CurrentChatThreadId = thread.Id;
            RebuildHistoryFromCurrentThread();
            SaveData();
            return true;
        }

        public static AstraChatThread GetCurrentChatThread()
        {
            NormalizeData();
            return EnsureCurrentChatThread();
        }

        public static void RebuildHistoryFromCurrentThread()
        {
            AstraChatThread thread = EnsureCurrentChatThread();
            Data.History.Clear();
            foreach (AstraChatMessage message in thread.Messages.TakeLast(160))
            {
                Data.History.Add(new Dictionary<string, string>
                {
                    { "role", string.IsNullOrWhiteSpace(message.Role) ? "assistant" : message.Role },
                    { "content", message.Content ?? "" }
                });
            }
        }

        public static IEnumerable<Dictionary<string, string>> GetModelHistory(int? count = null)
        {
            NormalizeData();

            // ChatThreads are persisted independently of the transient History cache. Reading
            // directly from the active thread lets Astra keep the conversation after a restart.
            IEnumerable<AstraChatMessage> messages = EnsureCurrentChatThread().Messages;
            if (count.HasValue)
                messages = messages.TakeLast(Math.Max(1, count.Value));

            return messages
                .Select(message => new Dictionary<string, string>
                {
                    { "role", string.IsNullOrWhiteSpace(message.Role) ? "assistant" : message.Role },
                    { "content", message.Content ?? "" }
                })
                .ToList();
        }

        public static List<AstraChatMessage> SearchChatMessages(string query, int limit = 12)
        {
            NormalizeData();
            if (string.IsNullOrWhiteSpace(query)) return new List<AstraChatMessage>();

            return Data.ChatThreads
                .SelectMany(t => t.Messages.Select(m => new { Thread = t, Message = m }))
                .Where(x => x.Message.Content.Contains(query, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(x => x.Message.CreatedAt)
                .Take(Math.Clamp(limit, 1, 50))
                .Select(x => new AstraChatMessage
                {
                    Id = x.Message.Id,
                    Role = x.Message.Role,
                    Content = $"[{x.Thread.Title}] {x.Message.Content}",
                    Source = x.Message.Source,
                    CreatedAt = x.Message.CreatedAt
                })
                .ToList();
        }

        public static AgentJobRecord AddAgentJob(string type, string summary, string status, string target = "", string details = "")
        {
            NormalizeData();
            var record = new AgentJobRecord
            {
                Type = type,
                Summary = summary,
                Status = status,
                Target = target,
                Details = details,
                RequestedAt = DateTime.Now,
                CompletedAt = status.Equals("completed", StringComparison.OrdinalIgnoreCase) ||
                              status.Equals("failed", StringComparison.OrdinalIgnoreCase) ||
                              status.Equals("blocked", StringComparison.OrdinalIgnoreCase)
                    ? DateTime.Now
                    : null
            };

            Data.AgentJobs.Add(record);
            SaveData();
            return record;
        }

        public static string CreateFileBackup(string originalPath, string action)
        {
            NormalizeData();
            if (!File.Exists(originalPath)) return "";

            string backupRoot = Path.Combine(AppDataDirectory, "agent_backups");
            Directory.CreateDirectory(backupRoot);

            string safeName = string.Join("_", Path.GetFileName(originalPath).Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries));
            string backupPath = Path.Combine(backupRoot, $"{DateTime.Now:yyyyMMdd_HHmmss_fff}_{safeName}");
            File.Copy(originalPath, backupPath, overwrite: false);

            Data.FileEditSnapshots.Add(new FileEditSnapshot
            {
                OriginalPath = originalPath,
                BackupPath = backupPath,
                Action = action,
                CreatedAt = DateTime.Now
            });

            SaveData();
            return backupPath;
        }

        public static string StartPomodoroSession(string title, int plannedMinutes, string source)
        {
            NormalizeData();
            var session = new PomodoroSession
            {
                Title = string.IsNullOrWhiteSpace(title) ? "Pomodoro" : title.Trim(),
                PlannedMinutes = Math.Clamp(plannedMinutes, 1, 240),
                Source = string.IsNullOrWhiteSpace(source) ? "manual" : source,
                StartedAt = DateTime.Now
            };

            Data.PomodoroSessions.Add(session);

            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (!Data.Stats.ContainsKey(today)) Data.Stats[today] = new DailyStat();
            Data.Stats[today].PomodorosStarted++;
            Data.Stats[today].UpdatedAt = DateTime.Now;
            session.UpdatedAt = DateTime.Now;

            SaveData();
            return session.Id;
        }

        public static void CompletePomodoroSession(string sessionId)
        {
            NormalizeData();
            PomodoroSession? session = Data.PomodoroSessions.FirstOrDefault(s => s.Id == sessionId);
            if (session == null) return;

            session.Completed = true;
            session.EndedAt = DateTime.Now;
            session.UpdatedAt = DateTime.Now;
            SaveData();
        }

        public static FocusPlan BuildFocusPlanFromUsage()
        {
            NormalizeData();
            var completed = Data.PomodoroSessions.Where(s => s.Completed || s.EndedAt.HasValue).ToList();
            var started = Data.PomodoroSessions.ToList();
            var source = completed.Count > 0 ? completed : started;

            int preferredHour = 20;
            if (source.Count > 0)
            {
                preferredHour = source
                    .GroupBy(s => s.StartedAt.Hour)
                    .OrderByDescending(g => g.Count())
                    .ThenBy(g => g.Key)
                    .First()
                    .Key;
            }

            int preferredEnd = Math.Min(23, preferredHour + 2);
            int workMinutes = 25;
            if (source.Count > 0)
            {
                double avg = source.Average(s => Math.Clamp(s.PlannedMinutes, 1, 240));
                workMinutes = avg < 20 ? 15 : avg > 45 ? 45 : 25;
            }

            var weekdayHints = source
                .GroupBy(s => s.StartedAt.DayOfWeek)
                .OrderByDescending(g => g.Count())
                .Take(3)
                .Select(g => $"{g.Key}: {g.Count()} phiên")
                .ToList();

            var plan = new FocusPlan
            {
                GeneratedAt = DateTime.Now,
                PreferredStartHour = preferredHour,
                PreferredEndHour = preferredEnd,
                SuggestedWorkMinutes = workMinutes,
                SuggestedBreakMinutes = workMinutes >= 45 ? 10 : 5,
                WeekdayHints = weekdayHints,
                Summary = source.Count == 0
                    ? "Chưa có dữ liệu Pomodoro. Astra sẽ bắt đầu bằng kế hoạch 25/5 nhẹ nhàng rồi tự điều chỉnh sau vài phiên."
                    : $"Astra tìm thấy {source.Count} phiên tập trung. Khung giờ tốt nhất đang nghiêng về khoảng {preferredHour:00}:00."
            };

            Data.FocusPlan = plan;
            SaveData();
            return plan;
        }

        public static void TrackDashboardOpen()
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (!Data.Stats.ContainsKey(today)) Data.Stats[today] = new DailyStat();
            Data.Stats[today].DashboardOpens++;
            Data.Stats[today].UpdatedAt = DateTime.Now;
            SaveData();
        }

        private static bool HydrateApiKey(string json)
        {
            bool needsSave = false;
            Data.ApiKeysByProvider = WithProviderComparer(Data.ApiKeysByProvider);
            Data.ProtectedApiKeysByProvider = WithProviderComparer(Data.ProtectedApiKeysByProvider);

            foreach (var key in Data.ProtectedApiKeysByProvider)
            {
                string provider = NormalizeProviderName(key.Key);
                string value = SecretProtector.Unprotect(key.Value);
                if (!string.IsNullOrWhiteSpace(value))
                    Data.ApiKeysByProvider[provider] = value.Trim();
            }

            if (!string.IsNullOrWhiteSpace(Data.ProtectedApiKey))
            {
                string value = SecretProtector.Unprotect(Data.ProtectedApiKey);
                string provider = NormalizeProviderName(Data.ApiProvider);
                if (!string.IsNullOrWhiteSpace(value) && !Data.ApiKeysByProvider.ContainsKey(provider))
                    Data.ApiKeysByProvider[provider] = value.Trim();
            }

            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("ApiKey", out JsonElement legacyApiKey))
                {
                    string value = legacyApiKey.GetString() ?? "";
                    string provider = NormalizeProviderName(Data.ApiProvider);
                    if (!string.IsNullOrWhiteSpace(value) && !Data.ApiKeysByProvider.ContainsKey(provider))
                    {
                        Data.ApiKeysByProvider[provider] = value.Trim();
                        needsSave = true;
                    }
                }
            }
            catch { }

            SyncActiveProviderSettings();
            return needsSave;
        }

        private static bool ImportLegacyTasks()
        {
            if (Data.Tasks.Count > 0) return false;

            string[] candidates =
            {
                GetDataFilePath("tasks.json"),
                GetLegacyDataFilePath("tasks.json")
            };

            foreach (string file in candidates)
            {
                if (!File.Exists(file)) continue;

                try
                {
                    var tasks = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file));
                    if (tasks == null || tasks.Count == 0) continue;

                    Data.Tasks = tasks;
                    HasSavedDatabase = true;
                    return true;
                }
                catch { }
            }

            return false;
        }

        private static bool ImportLegacySmolSettings()
        {
            bool changed = false;

            if (Data.Facts.TryGetValue("__PhysicsMode", out string? legacyMode) && int.TryParse(legacyMode, out int physicsMode))
            {
                Data.SmolConfig.PhysicsMode = Math.Clamp(physicsMode, 0, 2);
                changed = true;
            }

            Data.SmolConfig.Speed = Math.Clamp(Data.SmolConfig.Speed, 0.2, 3.0);
            Data.SmolConfig.Acceleration = Math.Clamp(Data.SmolConfig.Acceleration, 0.0, 2.0);
            Data.SmolConfig.MomentumBoost = Math.Clamp(Data.SmolConfig.MomentumBoost, 0.0, 2.0);
            Data.SmolConfig.BoostDurationSeconds = Math.Clamp(Data.SmolConfig.BoostDurationSeconds, 0.0, 12.0);
            Data.SmolConfig.Size = Math.Clamp(Data.SmolConfig.Size, 72.0, 220.0);

            return changed;
        }

        public static void NormalizeData()
        {
            Data ??= new AstraDatabase();
            Data.History ??= new ObservableCollection<Dictionary<string, string>>();
            Data.Facts ??= new Dictionary<string, string>();
            Data.ProtectedApiKey ??= "";
            Data.ProtectedApiKeysByProvider = WithProviderComparer(Data.ProtectedApiKeysByProvider);
            Data.ApiKeysByProvider = WithProviderComparer(Data.ApiKeysByProvider);
            Data.ApiModelsByProvider = WithProviderComparer(Data.ApiModelsByProvider);
            Data.ApiKey ??= "";
            Data.ApiProvider = NormalizeProviderName(Data.ApiProvider);
            Data.ApiModel = Data.ApiModel?.Trim() ?? "";
            SyncActiveProviderSettings();
            Data.SelectedPersona = string.IsNullOrWhiteSpace(Data.SelectedPersona) ||
                                   Data.SelectedPersona.Equals("Dịu dàng", StringComparison.OrdinalIgnoreCase) ||
                                   Data.SelectedPersona.Equals("Kind, Friendly", StringComparison.OrdinalIgnoreCase)
                ? "Helpful"
                : Data.SelectedPersona;
            Data.SystemPrompt ??= "";
            Data.CurrentOutfit = string.IsNullOrWhiteSpace(Data.CurrentOutfit) ? "Default" : Data.CurrentOutfit;
            Data.UserProfiles ??= new List<AstraUserProfile>();
            Data.ChatThreads ??= new List<AstraChatThread>();
            Data.CurrentUserId ??= "";
            Data.CurrentChatThreadId ??= "";
            Data.Tasks ??= new Dictionary<string, string>();
            Data.Events ??= new List<AstraEvent>();
            Data.Stats ??= new Dictionary<string, DailyStat>();
            Data.AgentJobs ??= new List<AgentJobRecord>();
            Data.FileEditSnapshots ??= new List<FileEditSnapshot>();
            Data.PomodoroSessions ??= new List<PomodoroSession>();
            Data.PomodoroPlans ??= new List<PomodoroGoalPlan>();
            Data.PomodoroActivityRules ??= new List<PomodoroActivityRule>();
            Data.PomodoroActivityRecords ??= new List<PomodoroActivityRecord>();
            Data.PomodoroManagerConfig ??= new PomodoroManagerConfig();
            Data.ScheduledNotifications ??= new List<AstraScheduledNotification>();
            Data.FocusPlan ??= new FocusPlan();
            Data.LastOpenedDate ??= "";
            Data.LocalUserName ??= "";
            Data.NotiConfig ??= new NotificationConfig();
            Data.AgentConfig ??= new AgentConfig();
            Data.SmolConfig ??= new SmolAstraConfig();
            Data.UiConfig ??= new UiConfig();
            Data.CloudConfig ??= new CloudConfig();
            Data.GuidanceConfig ??= new GuidanceConfig();
            Data.GuidanceConfig.TopicStates = WithStringComparer(Data.GuidanceConfig.TopicStates);
            Data.GuidanceConfig.TopicUpdatedAt = WithDateComparer(Data.GuidanceConfig.TopicUpdatedAt);
            Data.CloudConfig.SupabaseUrl = (Data.CloudConfig.SupabaseUrl ?? "").Trim();
            Data.CloudConfig.ProtectedAnonKey ??= "";
            Data.CloudConfig.ProtectedAccessToken ??= "";
            Data.CloudConfig.ProtectedRefreshToken ??= "";
            Data.CloudConfig.UserId = (Data.CloudConfig.UserId ?? "").Trim();
            Data.CloudConfig.Email = (Data.CloudConfig.Email ?? "").Trim();
            Data.CloudConfig.LastSyncStatus ??= "";
            Data.CloudConfig.LastSyncError ??= "";
            Data.CloudConfig.ItemUpdatedAt = WithDateComparer(Data.CloudConfig.ItemUpdatedAt);
            Data.CloudConfig.ItemDeleted = WithBoolComparer(Data.CloudConfig.ItemDeleted);
            Data.CloudConfig.TaskLineIds = WithStringComparer(Data.CloudConfig.TaskLineIds);

            Data.NotiConfig.DurationSeconds = Math.Clamp(Data.NotiConfig.DurationSeconds, 1, 60);
            Data.AgentConfig.ReminderLeadMinutes = Math.Clamp(Data.AgentConfig.ReminderLeadMinutes, 0, 1440);
            Data.AgentConfig.BigChatBackgroundPath ??= "";
            Data.PomodoroManagerConfig.WorkMinutes = Math.Clamp(Data.PomodoroManagerConfig.WorkMinutes, 1, 240);
            Data.PomodoroManagerConfig.BreakMinutes = Math.Clamp(Data.PomodoroManagerConfig.BreakMinutes, 0, 60);
            Data.PomodoroManagerConfig.FocusAudioKeywords ??= new List<string>();
            Data.UiConfig.DashboardDesign = NormalizeUiDesign(Data.UiConfig.DashboardDesign);
            Data.UiConfig.WardrobeDesign = NormalizeUiDesign(Data.UiConfig.WardrobeDesign);
            Data.UiConfig.SettingsDesign = NormalizeUiDesign(Data.UiConfig.SettingsDesign);
            Data.UiConfig.LanguageCode = NormalizeLanguageCode(Data.UiConfig.LanguageCode);
            Data.SmolConfig.PhysicsMode = Math.Clamp(Data.SmolConfig.PhysicsMode, 0, 2);
            Data.SmolConfig.Speed = Math.Clamp(Data.SmolConfig.Speed, 0.2, 3.0);
            Data.SmolConfig.Acceleration = Math.Clamp(Data.SmolConfig.Acceleration, 0.0, 2.0);
            Data.SmolConfig.MomentumBoost = Math.Clamp(Data.SmolConfig.MomentumBoost, 0.0, 2.0);
            Data.SmolConfig.BoostDurationSeconds = Math.Clamp(Data.SmolConfig.BoostDurationSeconds, 0.0, 12.0);
            Data.SmolConfig.Size = Math.Clamp(Data.SmolConfig.Size, 72.0, 220.0);
            MigrateLegacyTutorialState();
            MigrateLifecycleMemories();

            foreach (AstraEvent item in Data.Events)
            {
                if (item.UpdatedAt == DateTime.MinValue)
                    item.UpdatedAt = DateTime.Now;
            }

            foreach (DailyStat item in Data.Stats.Values)
            {
                if (item.UpdatedAt == DateTime.MinValue)
                    item.UpdatedAt = DateTime.Now;
            }

            foreach (PomodoroSession item in Data.PomodoroSessions)
            {
                item.PlanStepId ??= "";
                item.AbandonReason ??= "";
                if (item.UpdatedAt == DateTime.MinValue)
                    item.UpdatedAt = item.EndedAt ?? item.StartedAt;
            }

            foreach (PomodoroGoalPlan plan in Data.PomodoroPlans)
            {
                plan.Goal ??= "";
                plan.Status ??= "active";
                plan.Steps ??= new List<PomodoroPlanStep>();
                foreach (PomodoroPlanStep step in plan.Steps)
                {
                    step.Title ??= "";
                    step.Status ??= "planned";
                    step.MissReason ??= "";
                }
            }

            foreach (PomodoroActivityRule rule in Data.PomodoroActivityRules)
            {
                rule.MatchType ??= "title";
                rule.Pattern ??= "";
                rule.Classification ??= "neutral";
            }

            foreach (PomodoroActivityRecord record in Data.PomodoroActivityRecords)
            {
                record.SessionId ??= "";
                record.ProcessName ??= "";
                record.WindowTitle ??= "";
                record.ActivityKey ??= "";
                record.Classification ??= "neutral";
            }

            if (Data.UserProfiles.Count == 0)
            {
                var user = new AstraUserProfile();
                Data.UserProfiles.Add(user);
                Data.CurrentUserId = user.Id;
            }
            else if (string.IsNullOrWhiteSpace(Data.CurrentUserId) || !Data.UserProfiles.Any(u => u.Id == Data.CurrentUserId))
            {
                Data.CurrentUserId = Data.UserProfiles[0].Id;
            }

            foreach (AstraChatThread thread in Data.ChatThreads)
            {
                thread.Messages ??= new List<AstraChatMessage>();
                thread.Title = string.IsNullOrWhiteSpace(thread.Title) ? "Astra Chat" : thread.Title;
            }

            if (Data.ChatThreads.Count == 0)
            {
                var thread = new AstraChatThread();
                foreach (var message in Data.History)
                {
                    if (!message.TryGetValue("content", out string? content)) continue;
                    message.TryGetValue("role", out string? role);
                    thread.Messages.Add(new AstraChatMessage
                    {
                        Role = string.IsNullOrWhiteSpace(role) ? "assistant" : role!,
                        Content = content ?? "",
                        CreatedAt = DateTime.Now,
                        Source = "legacy"
                    });
                }

                if (thread.Messages.Count > 0)
                    thread.Title = BuildThreadTitle(thread.Messages.FirstOrDefault(m => m.Role == "user")?.Content ?? thread.Messages[0].Content);

                Data.ChatThreads.Add(thread);
                Data.CurrentChatThreadId = thread.Id;
            }
            else if (string.IsNullOrWhiteSpace(Data.CurrentChatThreadId) || !Data.ChatThreads.Any(t => t.Id == Data.CurrentChatThreadId))
            {
                Data.CurrentChatThreadId = Data.ChatThreads.OrderByDescending(t => t.UpdatedAt).First().Id;
            }
        }

        private static void MigrateLegacyTutorialState()
        {
            if (Data.GuidanceConfig.TopicStates.Count > 0) return;
            if (!Data.Facts.TryGetValue("__TutorialDone", out string? legacyDone)) return;
            if (!string.Equals(legacyDone, "true", StringComparison.OrdinalIgnoreCase)) return;

            foreach (string topic in new[] { "drag", "chat", "dashboard", "note", "pomodoro" })
            {
                Data.GuidanceConfig.TopicStates[topic] = "dismissed";
                Data.GuidanceConfig.TopicUpdatedAt[topic] = DateTime.Now;
            }
        }

        private static Dictionary<string, string> WithProviderComparer(Dictionary<string, string>? source)
        {
            var target = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (source == null) return target;

            foreach (var item in source)
            {
                string provider = NormalizeProviderName(item.Key);
                string value = item.Value?.Trim() ?? "";
                if (!string.IsNullOrWhiteSpace(value))
                    target[provider] = value;
            }

            return target;
        }

        private static Dictionary<string, DateTime> WithDateComparer(Dictionary<string, DateTime>? source)
        {
            var target = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
            if (source == null) return target;

            foreach (var item in source)
            {
                string key = item.Key?.Trim() ?? "";
                if (!string.IsNullOrWhiteSpace(key))
                    target[key] = item.Value == DateTime.MinValue ? DateTime.Now : item.Value;
            }

            return target;
        }

        private static Dictionary<string, string> WithStringComparer(Dictionary<string, string>? source)
        {
            var target = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (source == null) return target;

            foreach (var item in source)
            {
                string key = item.Key?.Trim() ?? "";
                string value = item.Value?.Trim() ?? "";
                if (!string.IsNullOrWhiteSpace(key) && !string.IsNullOrWhiteSpace(value))
                    target[key] = value;
            }

            return target;
        }

        private static Dictionary<string, bool> WithBoolComparer(Dictionary<string, bool>? source)
        {
            var target = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            if (source == null) return target;

            foreach (var item in source)
            {
                string key = item.Key?.Trim() ?? "";
                if (!string.IsNullOrWhiteSpace(key))
                    target[key] = item.Value;
            }

            return target;
        }

        public static string NormalizeUiDesign(string? design)
        {
            return string.Equals((design ?? "").Trim(), "Classic", StringComparison.OrdinalIgnoreCase)
                ? "Classic"
                : "Modern";
        }

        private static void MigrateLifecycleMemories()
        {
            if (Data.Facts.ContainsKey(LifecycleMemoryMigrationKey))
                return;

            if (Data.HasCompletedOnboarding)
                Data.Facts[OnboardingMemoryKey] = "Astra has completed first-run onboarding with this user.";

            if (Data.GuidanceConfig.TopicStates.Count > 0 ||
                Data.Facts.TryGetValue("__TutorialDone", out string? tutorialDone) &&
                string.Equals(tutorialDone, "true", StringComparison.OrdinalIgnoreCase))
            {
                Data.Facts[TutorialMemoryKey] = "Astra has completed the introductory contextual tutorial with this user.";
            }

            Data.HasCompletedOnboarding = false;
            Data.Facts[LifecycleMemoryMigrationKey] = DateTime.UtcNow.ToString("O");
        }

        public static string NormalizeLanguageCode(string? code)
        {
            string clean = (code ?? "").Trim();
            if (clean.Length < 2 || clean.Length > 24)
                return "en";

            foreach (char c in clean)
            {
                if (!char.IsLetterOrDigit(c) && c != '-' && c != '_')
                    return "en";
            }

            return clean;
        }

        private static void SyncActiveProviderSettings()
        {
            Data.ApiProvider = NormalizeProviderName(Data.ApiProvider);
            Data.ApiKey = Data.ApiKey?.Trim() ?? "";
            Data.ApiModel = Data.ApiModel?.Trim() ?? "";

            if (!string.IsNullOrWhiteSpace(Data.ApiKey))
                Data.ApiKeysByProvider[Data.ApiProvider] = Data.ApiKey;
            else if (Data.ApiKeysByProvider.TryGetValue(Data.ApiProvider, out string? providerKey))
                Data.ApiKey = providerKey.Trim();

            if (!string.IsNullOrWhiteSpace(Data.ApiModel))
                Data.ApiModelsByProvider[Data.ApiProvider] = Data.ApiModel;
            else if (Data.ApiModelsByProvider.TryGetValue(Data.ApiProvider, out string? providerModel) && !string.IsNullOrWhiteSpace(providerModel))
                Data.ApiModel = providerModel.Trim();
            else
                Data.ApiModel = GetDefaultModelForProvider(Data.ApiProvider);

            Data.ApiModelsByProvider[Data.ApiProvider] = Data.ApiModel;
        }

        private static AstraChatThread EnsureCurrentChatThread()
        {
            if (Data.ChatThreads.Count == 0)
            {
                var thread = new AstraChatThread();
                Data.ChatThreads.Add(thread);
                Data.CurrentChatThreadId = thread.Id;
                return thread;
            }

            AstraChatThread? current = Data.ChatThreads.FirstOrDefault(t => t.Id == Data.CurrentChatThreadId);
            if (current != null) return current;

            current = Data.ChatThreads.OrderByDescending(t => t.UpdatedAt).First();
            Data.CurrentChatThreadId = current.Id;
            return current;
        }

        private static string BuildThreadTitle(string content)
        {
            string title = string.Join(" ", (content ?? "").Split(new[] { '\r', '\n', '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries));
            if (string.IsNullOrWhiteSpace(title)) return "Astra Chat";
            return title.Length > 46 ? title[..46] + "..." : title;
        }

        private static void TrimRuntimeData()
        {
            while (Data.History.Count > 160) Data.History.RemoveAt(0);

            foreach (AstraChatThread thread in Data.ChatThreads)
            {
                thread.Messages ??= new List<AstraChatMessage>();
                while (thread.Messages.Count > 1000)
                    thread.Messages.RemoveAt(0);
            }

            Data.AgentJobs = Data.AgentJobs.OrderByDescending(j => j.RequestedAt).Take(250).OrderBy(j => j.RequestedAt).ToList();
            Data.FileEditSnapshots = Data.FileEditSnapshots.OrderByDescending(s => s.CreatedAt).Take(200).OrderBy(s => s.CreatedAt).ToList();
            Data.PomodoroSessions = Data.PomodoroSessions.OrderByDescending(s => s.StartedAt).Take(500).OrderBy(s => s.StartedAt).ToList();
            Data.PomodoroPlans = Data.PomodoroPlans.OrderByDescending(p => p.CreatedAt).Take(100).OrderBy(p => p.CreatedAt).ToList();
            Data.PomodoroActivityRecords = Data.PomodoroActivityRecords.OrderByDescending(r => r.DetectedAt).Take(2500).OrderBy(r => r.DetectedAt).ToList();
            Data.PomodoroActivityRules = Data.PomodoroActivityRules.OrderByDescending(r => r.UpdatedAt).Take(250).OrderBy(r => r.UpdatedAt).ToList();
            Data.ScheduledNotifications = Data.ScheduledNotifications.OrderByDescending(n => n.CreatedAt).Take(500).OrderBy(n => n.CreatedAt).ToList();
        }

        private static void EnsureDataDirectory()
        {
            Directory.CreateDirectory(AppDataDirectory);
        }

        private static string GetLegacyDataFilePath(string fileName)
        {
            return Path.Combine(AppContext.BaseDirectory, Path.GetFileName(fileName));
        }
    }
}
