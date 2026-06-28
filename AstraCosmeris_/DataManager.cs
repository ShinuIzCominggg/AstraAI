using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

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
    }

    public class DailyStat
    {
        public int DashboardOpens { get; set; } = 0;
        public int NotesCreated { get; set; } = 0;
        public int PomodorosCompleted { get; set; } = 0;
        public double ScreenTimeMinutes { get; set; } = 0;
        public int TasksCompleted { get; set; } = 0;
    }

    public class NotificationConfig
    {
        public bool EnableSound { get; set; } = true;
        public int DurationSeconds { get; set; } = 5;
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

    public class AstraDatabase
    {
        public ObservableCollection<Dictionary<string, string>> History { get; set; } = new();
        public Dictionary<string, string> Facts { get; set; } = new();

        [JsonIgnore]
        public string ApiKey { get; set; } = "";

        public string ProtectedApiKey { get; set; } = "";
        public string ApiProvider { get; set; } = "Groq";
        public string ApiModel { get; set; } = "";

        public string SelectedPersona { get; set; } = "Dịu dàng";
        public string SystemPrompt { get; set; } = "Bạn là Astra, một trợ lý ảo mang tính cách của một cô gái nhút nhát, hướng nội nhưng vô cùng dịu dàng...";

        public string CurrentOutfit { get; set; } = "Default";

        public Dictionary<string, string> Tasks { get; set; } = new();
        public List<AstraEvent> Events { get; set; } = new();
        public Dictionary<string, DailyStat> Stats { get; set; } = new();
        public string LastOpenedDate { get; set; } = "";

        public NotificationConfig NotiConfig { get; set; } = new NotificationConfig();
        public SmolAstraConfig SmolConfig { get; set; } = new SmolAstraConfig();
    }

    public static class DataManager
    {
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
                    while (Data.History.Count > 10) Data.History.RemoveAt(0);

                    Data.ProtectedApiKey = SecretProtector.Protect(Data.ApiKey);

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

        public static void TrackDashboardOpen()
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (!Data.Stats.ContainsKey(today)) Data.Stats[today] = new DailyStat();
            Data.Stats[today].DashboardOpens++;
            SaveData();
        }

        private static bool HydrateApiKey(string json)
        {
            if (!string.IsNullOrWhiteSpace(Data.ProtectedApiKey))
            {
                Data.ApiKey = SecretProtector.Unprotect(Data.ProtectedApiKey);
                return false;
            }

            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("ApiKey", out JsonElement legacyApiKey))
                {
                    Data.ApiKey = legacyApiKey.GetString() ?? "";
                    return !string.IsNullOrEmpty(Data.ApiKey);
                }
            }
            catch { }

            return false;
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
            Data.ApiKey ??= "";
            Data.ApiProvider = string.IsNullOrWhiteSpace(Data.ApiProvider) ? "Groq" : Data.ApiProvider;
            Data.ApiModel ??= "";
            Data.SelectedPersona = string.IsNullOrWhiteSpace(Data.SelectedPersona) ? "Dịu dàng" : Data.SelectedPersona;
            Data.SystemPrompt ??= "";
            Data.CurrentOutfit = string.IsNullOrWhiteSpace(Data.CurrentOutfit) ? "Default" : Data.CurrentOutfit;
            Data.Tasks ??= new Dictionary<string, string>();
            Data.Events ??= new List<AstraEvent>();
            Data.Stats ??= new Dictionary<string, DailyStat>();
            Data.LastOpenedDate ??= "";
            Data.NotiConfig ??= new NotificationConfig();
            Data.SmolConfig ??= new SmolAstraConfig();

            Data.NotiConfig.DurationSeconds = Math.Clamp(Data.NotiConfig.DurationSeconds, 1, 60);
            Data.SmolConfig.PhysicsMode = Math.Clamp(Data.SmolConfig.PhysicsMode, 0, 2);
            Data.SmolConfig.Speed = Math.Clamp(Data.SmolConfig.Speed, 0.2, 3.0);
            Data.SmolConfig.Acceleration = Math.Clamp(Data.SmolConfig.Acceleration, 0.0, 2.0);
            Data.SmolConfig.MomentumBoost = Math.Clamp(Data.SmolConfig.MomentumBoost, 0.0, 2.0);
            Data.SmolConfig.BoostDurationSeconds = Math.Clamp(Data.SmolConfig.BoostDurationSeconds, 0.0, 12.0);
            Data.SmolConfig.Size = Math.Clamp(Data.SmolConfig.Size, 72.0, 220.0);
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
