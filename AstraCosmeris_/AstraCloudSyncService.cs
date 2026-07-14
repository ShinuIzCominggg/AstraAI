using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace AstraCosmeris_
{
    public class AstraCloudSyncResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = "";
        public DateTime? SyncedAt { get; set; }
    }

    public static class AstraCloudSyncService
    {
        private const string DesktopSource = "astra-desktop";

        public static void SaveCloudSettings(string supabaseUrl, string anonKey)
        {
            DataManager.NormalizeData();
            CloudConfig config = DataManager.Data.CloudConfig;
            config.SupabaseUrl = NormalizeUrl(supabaseUrl);
            if (!string.IsNullOrWhiteSpace(anonKey))
                config.SetAnonKey(anonKey);
            DataManager.SaveData();
        }

        public static string GetAnonKey()
        {
            DataManager.NormalizeData();
            return DataManager.Data.CloudConfig.GetAnonKey();
        }

        public static async Task<AstraCloudSyncResult> SignInAsync(string supabaseUrl, string anonKey, string email, string password)
        {
            SaveCloudSettings(supabaseUrl, anonKey);
            var client = new AstraCloudClient(DataManager.Data.CloudConfig.SupabaseUrl, DataManager.Data.CloudConfig.GetAnonKey());
            AstraCloudAuthSession session = await client.SignInAsync(email.Trim(), password);
            SaveSession(session);
            return await SyncNowAsync();
        }

        public static async Task<AstraCloudSyncResult> SignUpAsync(string supabaseUrl, string anonKey, string email, string password)
        {
            SaveCloudSettings(supabaseUrl, anonKey);
            var client = new AstraCloudClient(DataManager.Data.CloudConfig.SupabaseUrl, DataManager.Data.CloudConfig.GetAnonKey());
            AstraCloudAuthSession session = await client.SignUpAsync(email.Trim(), password);
            SaveSession(session);
            return await SyncNowAsync();
        }

        public static void SignOut()
        {
            DataManager.NormalizeData();
            CloudConfig config = DataManager.Data.CloudConfig;
            config.ClearSession();
            config.LastSyncStatus = "Signed out";
            config.LastSyncError = "";
            DataManager.SaveData();
        }

        public static async Task<AstraCloudSyncResult> SyncNowAsync()
        {
            DataManager.NormalizeData();
            CloudConfig config = DataManager.Data.CloudConfig;
            config.LastSyncStatus = "Syncing...";
            config.LastSyncError = "";
            DataManager.SaveData();

            try
            {
                AstraCloudClient client = await CreateSignedClientAsync();
                await UpsertProfileAsync(client);

                var remoteTasksTask = client.GetRowsAsync<CloudTaskRow>("tasks", "select=*&order=updated_at.asc");
                var remoteNotesTask = client.GetRowsAsync<CloudNoteRow>("notes", "select=*&order=updated_at.asc");
                var remoteEventsTask = client.GetRowsAsync<CloudCalendarEventRow>("calendar_events", "select=*&order=updated_at.asc");
                var remoteUsageTask = client.GetRowsAsync<CloudUsageDailyRow>("usage_daily", "select=*&order=updated_at.asc");
                var remotePomodoroTask = client.GetRowsAsync<CloudPomodoroSessionRow>("pomodoro_sessions", "select=*&order=updated_at.asc");

                await Task.WhenAll(remoteTasksTask, remoteNotesTask, remoteEventsTask, remoteUsageTask, remotePomodoroTask);

                await SyncTasksAsync(client, remoteTasksTask.Result);
                await SyncNotesAsync(client, remoteNotesTask.Result);
                await SyncEventsAsync(client, remoteEventsTask.Result);
                await SyncUsageAsync(client, remoteUsageTask.Result);
                await SyncPomodoroAsync(client, remotePomodoroTask.Result);

                DateTime syncedAt = DateTime.Now;
                config.LastSyncAt = syncedAt;
                config.LastSyncStatus = $"Synced {syncedAt:g}";
                config.LastSyncError = "";
                DataManager.SaveData();

                return new AstraCloudSyncResult
                {
                    Success = true,
                    Message = config.LastSyncStatus,
                    SyncedAt = syncedAt
                };
            }
            catch (Exception ex)
            {
                config.LastSyncStatus = "Sync failed";
                config.LastSyncError = ex.Message;
                DataManager.SaveData();

                return new AstraCloudSyncResult
                {
                    Success = false,
                    Message = ex.Message
                };
            }
        }

        private static async Task<AstraCloudClient> CreateSignedClientAsync()
        {
            CloudConfig config = DataManager.Data.CloudConfig;
            string anonKey = config.GetAnonKey();
            string accessToken = config.GetAccessToken();

            if (string.IsNullOrWhiteSpace(config.SupabaseUrl) || string.IsNullOrWhiteSpace(anonKey))
                throw new InvalidOperationException("Add Supabase URL and anon key first.");
            if (string.IsNullOrWhiteSpace(accessToken))
                throw new InvalidOperationException("Sign in before syncing.");

            if (config.AccessTokenExpiresAt.HasValue && config.AccessTokenExpiresAt.Value <= DateTime.UtcNow.AddMinutes(2))
            {
                string refreshToken = config.GetRefreshToken();
                if (!string.IsNullOrWhiteSpace(refreshToken))
                {
                    var refreshClient = new AstraCloudClient(config.SupabaseUrl, anonKey);
                    AstraCloudAuthSession session = await refreshClient.RefreshAsync(refreshToken);
                    SaveSession(session);
                    accessToken = session.AccessToken;
                }
            }

            return new AstraCloudClient(config.SupabaseUrl, anonKey, accessToken);
        }

        private static void SaveSession(AstraCloudAuthSession session)
        {
            DataManager.NormalizeData();
            CloudConfig config = DataManager.Data.CloudConfig;
            config.UserId = session.UserId;
            config.Email = session.Email;
            config.AccessTokenExpiresAt = session.ExpiresAt;
            config.SetAccessToken(session.AccessToken);
            config.SetRefreshToken(session.RefreshToken);
            config.LastSyncStatus = $"Signed in as {session.Email}";
            config.LastSyncError = "";
            DataManager.SaveData();
        }

        private static async Task UpsertProfileAsync(AstraCloudClient client)
        {
            CloudConfig config = DataManager.Data.CloudConfig;
            await client.UpsertRowsAsync("profiles", new[]
            {
                new CloudProfileRow
                {
                    Id = config.UserId,
                    Email = config.Email,
                    DisplayName = "",
                    UpdatedAt = ToRemoteTime(DateTime.UtcNow),
                    Deleted = false
                }
            });
        }

        private static async Task SyncTasksAsync(AstraCloudClient client, List<CloudTaskRow> remoteRows)
        {
            CloudConfig config = DataManager.Data.CloudConfig;
            List<CloudTaskRow> localRows = BuildLocalTaskRows();
            var rowsById = localRows.ToDictionary(row => row.Id, StringComparer.OrdinalIgnoreCase);
            var touchedDates = new HashSet<string>(localRows.Select(row => NormalizeTaskDate(row.Due)), StringComparer.OrdinalIgnoreCase);

            foreach (CloudTaskRow remote in remoteRows)
            {
                string date = NormalizeTaskDate(remote.Due);
                if (string.IsNullOrWhiteSpace(date))
                    continue;

                touchedDates.Add(date);
                rowsById.TryGetValue(remote.Id, out CloudTaskRow? local);
                DateTime remoteUpdated = ParseRemoteTime(remote.UpdatedAt);
                DateTime localUpdated = local == null ? DateTime.MinValue : ParseRemoteTime(local.UpdatedAt);

                if (remote.Deleted)
                {
                    if (local == null || remoteUpdated >= localUpdated)
                        rowsById.Remove(remote.Id);
                    continue;
                }

                if (local == null || remoteUpdated > localUpdated)
                    rowsById[remote.Id] = remote;
            }

            ApplyTaskRows(rowsById.Values.Where(row => !row.Deleted).ToList(), touchedDates);
            List<CloudTaskRow> rowsToUpload = BuildLocalTaskRows();
            if (rowsToUpload.Count > 0)
                await client.UpsertRowsAsync("tasks", rowsToUpload);

            foreach (string deletedId in GetDeletedTaskIds(rowsToUpload))
            {
                await client.PatchRowAsync("tasks", deletedId, new Dictionary<string, object?>
                {
                    ["deleted"] = true,
                    ["updated_at"] = ToRemoteTime(DateTime.UtcNow)
                });
            }
        }

        private static async Task SyncNotesAsync(AstraCloudClient client, List<CloudNoteRow> remoteRows)
        {
            NoteManager.LoadNotes();
            NormalizeNotes();

            CloudConfig config = DataManager.Data.CloudConfig;
            var notesById = NoteManager.AllNotes.ToDictionary(note => note.Id, StringComparer.OrdinalIgnoreCase);

            foreach (CloudNoteRow remote in remoteRows)
            {
                notesById.TryGetValue(remote.Id, out AstraNote? local);
                DateTime remoteUpdated = ParseRemoteTime(remote.UpdatedAt);
                DateTime localUpdated = local?.UpdatedAt ?? DateTime.MinValue;
                DateTime localDeleteUpdated = GetItemUpdatedAt($"note:{remote.Id}");

                if (remote.Deleted)
                {
                    if (local != null && remoteUpdated >= localUpdated)
                    {
                        NoteManager.AllNotes.Remove(local);
                        config.ItemDeleted[$"note:{remote.Id}"] = true;
                        config.ItemUpdatedAt[$"note:{remote.Id}"] = remoteUpdated;
                    }
                    continue;
                }

                if (localDeleteUpdated > remoteUpdated)
                    continue;

                if (local == null)
                {
                    NoteManager.AllNotes.Add(ToLocalNote(remote));
                    continue;
                }

                if (remoteUpdated > localUpdated)
                    ApplyRemoteNote(local, remote);
            }

            NoteManager.SaveNotes();

            List<CloudNoteRow> rowsToUpload = NoteManager.AllNotes
                .Where(note => !config.ItemDeleted.ContainsKey($"note:{note.Id}"))
                .Select(ToCloudNoteRow)
                .ToList();

            if (rowsToUpload.Count > 0)
                await client.UpsertRowsAsync("notes", rowsToUpload);

            foreach (var item in config.ItemDeleted.Where(item => item.Key.StartsWith("note:", StringComparison.OrdinalIgnoreCase)).ToList())
            {
                string id = item.Key["note:".Length..];
                DateTime deletedAt = GetItemUpdatedAt(item.Key);
                CloudNoteRow? remote = remoteRows.FirstOrDefault(row => row.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
                if (remote == null || deletedAt >= ParseRemoteTime(remote.UpdatedAt))
                {
                    await client.PatchRowAsync("notes", id, new Dictionary<string, object?>
                    {
                        ["deleted"] = true,
                        ["updated_at"] = ToRemoteTime(deletedAt)
                    });
                }
            }
        }

        private static async Task SyncEventsAsync(AstraCloudClient client, List<CloudCalendarEventRow> remoteRows)
        {
            CloudConfig config = DataManager.Data.CloudConfig;
            var eventsById = DataManager.Data.Events.ToDictionary(item => item.Id, StringComparer.OrdinalIgnoreCase);

            foreach (CloudCalendarEventRow remote in remoteRows)
            {
                eventsById.TryGetValue(remote.Id, out AstraEvent? local);
                DateTime remoteUpdated = ParseRemoteTime(remote.UpdatedAt);
                DateTime localUpdated = local?.UpdatedAt ?? DateTime.MinValue;
                DateTime localDeleteUpdated = GetItemUpdatedAt($"event:{remote.Id}");

                if (remote.Deleted)
                {
                    if (local != null && remoteUpdated >= localUpdated)
                    {
                        DataManager.Data.Events.Remove(local);
                        config.ItemDeleted[$"event:{remote.Id}"] = true;
                        config.ItemUpdatedAt[$"event:{remote.Id}"] = remoteUpdated;
                    }
                    continue;
                }

                if (localDeleteUpdated > remoteUpdated)
                    continue;

                if (local == null)
                {
                    DataManager.Data.Events.Add(ToLocalEvent(remote));
                    continue;
                }

                if (remoteUpdated > localUpdated)
                    ApplyRemoteEvent(local, remote);
            }

            List<CloudCalendarEventRow> rowsToUpload = DataManager.Data.Events
                .Where(item => !config.ItemDeleted.ContainsKey($"event:{item.Id}"))
                .Select(ToCloudEventRow)
                .ToList();

            if (rowsToUpload.Count > 0)
                await client.UpsertRowsAsync("calendar_events", rowsToUpload);

            foreach (var item in config.ItemDeleted.Where(item => item.Key.StartsWith("event:", StringComparison.OrdinalIgnoreCase)).ToList())
            {
                string id = item.Key["event:".Length..];
                DateTime deletedAt = GetItemUpdatedAt(item.Key);
                CloudCalendarEventRow? remote = remoteRows.FirstOrDefault(row => row.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
                if (remote == null || deletedAt >= ParseRemoteTime(remote.UpdatedAt))
                {
                    await client.PatchRowAsync("calendar_events", id, new Dictionary<string, object?>
                    {
                        ["deleted"] = true,
                        ["updated_at"] = ToRemoteTime(deletedAt)
                    });
                }
            }
        }

        private static async Task SyncUsageAsync(AstraCloudClient client, List<CloudUsageDailyRow> remoteRows)
        {
            foreach (CloudUsageDailyRow remote in remoteRows.Where(row => !row.Deleted))
            {
                if (string.IsNullOrWhiteSpace(remote.Date))
                    continue;

                DataManager.Data.Stats.TryGetValue(remote.Date, out DailyStat? local);
                DateTime remoteUpdated = ParseRemoteTime(remote.UpdatedAt);
                DateTime localUpdated = local?.UpdatedAt ?? DateTime.MinValue;

                if (local == null || remoteUpdated > localUpdated)
                {
                    DataManager.Data.Stats[remote.Date] = new DailyStat
                    {
                        DashboardOpens = remote.DashboardOpens,
                        NotesCreated = remote.NotesCreated,
                        PomodorosStarted = remote.PomodorosStarted,
                        PomodorosCompleted = remote.PomodorosCompleted,
                        ScreenTimeMinutes = remote.ScreenTimeMinutes,
                        TasksCompleted = remote.TasksCompleted,
                        UpdatedAt = remoteUpdated
                    };
                }
            }

            List<CloudUsageDailyRow> rowsToUpload = DataManager.Data.Stats.Select(ToCloudUsageRow).ToList();
            if (rowsToUpload.Count > 0)
                await client.UpsertRowsAsync("usage_daily", rowsToUpload);
        }

        private static async Task SyncPomodoroAsync(AstraCloudClient client, List<CloudPomodoroSessionRow> remoteRows)
        {
            var sessionsById = DataManager.Data.PomodoroSessions.ToDictionary(item => item.Id, StringComparer.OrdinalIgnoreCase);

            foreach (CloudPomodoroSessionRow remote in remoteRows.Where(row => !row.Deleted))
            {
                sessionsById.TryGetValue(remote.Id, out PomodoroSession? local);
                DateTime remoteUpdated = ParseRemoteTime(remote.UpdatedAt);
                DateTime localUpdated = local?.UpdatedAt ?? DateTime.MinValue;

                if (local == null)
                {
                    DataManager.Data.PomodoroSessions.Add(ToLocalPomodoro(remote));
                    continue;
                }

                if (remoteUpdated > localUpdated)
                    ApplyRemotePomodoro(local, remote);
            }

            List<CloudPomodoroSessionRow> rowsToUpload = DataManager.Data.PomodoroSessions.Select(ToCloudPomodoroRow).ToList();
            if (rowsToUpload.Count > 0)
                await client.UpsertRowsAsync("pomodoro_sessions", rowsToUpload);
        }

        private static List<CloudTaskRow> BuildLocalTaskRows()
        {
            CloudConfig config = DataManager.Data.CloudConfig;
            var rows = new List<CloudTaskRow>();

            foreach (var pair in DataManager.Data.Tasks.OrderBy(item => item.Key))
            {
                string date = NormalizeTaskDate(pair.Key);
                if (string.IsNullOrWhiteSpace(date))
                    continue;

                string[] lines = (pair.Value ?? "")
                    .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(line => line.Trim())
                    .Where(line => !string.IsNullOrWhiteSpace(line))
                    .ToArray();

                for (int i = 0; i < lines.Length; i++)
                {
                    string lineKey = TaskLineKey(date, i);
                    if (!config.TaskLineIds.TryGetValue(lineKey, out string? id) || string.IsNullOrWhiteSpace(id))
                    {
                        id = $"desktop-task-{date}-{i}";
                        config.TaskLineIds[lineKey] = id;
                    }

                    string itemKey = $"task:{id}";
                    DateTime updatedAt = GetItemUpdatedAt(itemKey);
                    if (updatedAt == DateTime.MinValue)
                    {
                        updatedAt = GetItemUpdatedAt($"tasks:{date}");
                        if (updatedAt == DateTime.MinValue)
                            updatedAt = DateTime.Now;
                        config.ItemUpdatedAt[itemKey] = updatedAt;
                    }

                    rows.Add(new CloudTaskRow
                    {
                        Id = id,
                        UserId = config.UserId,
                        Title = lines[i],
                        Due = date,
                        Done = lines[i].StartsWith("[x]", StringComparison.OrdinalIgnoreCase),
                        Source = DesktopSource,
                        UpdatedAt = ToRemoteTime(updatedAt),
                        Deleted = false
                    });
                }
            }

            return rows;
        }

        private static void ApplyTaskRows(List<CloudTaskRow> rows, HashSet<string> touchedDates)
        {
            CloudConfig config = DataManager.Data.CloudConfig;

            foreach (string date in touchedDates.Where(date => !string.IsNullOrWhiteSpace(date)))
            {
                var dateRows = rows
                    .Where(row => NormalizeTaskDate(row.Due).Equals(date, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(row => ParseRemoteTime(row.UpdatedAt))
                    .ThenBy(row => row.Title)
                    .ToList();

                if (dateRows.Count == 0)
                {
                    DataManager.Data.Tasks.Remove(date);
                    continue;
                }

                DataManager.Data.Tasks[date] = string.Join(Environment.NewLine, dateRows.Select(row => row.Title));

                for (int i = 0; i < dateRows.Count; i++)
                {
                    string lineKey = TaskLineKey(date, i);
                    config.TaskLineIds[lineKey] = dateRows[i].Id;
                    config.ItemUpdatedAt[$"task:{dateRows[i].Id}"] = ParseRemoteTime(dateRows[i].UpdatedAt);
                }
            }
        }

        private static IEnumerable<string> GetDeletedTaskIds(List<CloudTaskRow> currentRows)
        {
            var currentIds = currentRows.Select(row => row.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var item in DataManager.Data.CloudConfig.TaskLineIds.ToList())
            {
                if (currentIds.Contains(item.Value))
                    continue;

                yield return item.Value;
            }
        }

        private static void NormalizeNotes()
        {
            foreach (AstraNote note in NoteManager.AllNotes)
            {
                if (note.UpdatedAt == DateTime.MinValue)
                    note.UpdatedAt = DateTime.Now;
            }
        }

        private static CloudNoteRow ToCloudNoteRow(AstraNote note)
        {
            CloudConfig config = DataManager.Data.CloudConfig;
            string title = note.Content
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim())
                .FirstOrDefault(line => !string.IsNullOrWhiteSpace(line)) ?? "Untitled note";

            return new CloudNoteRow
            {
                Id = note.Id,
                UserId = config.UserId,
                Title = title,
                Body = note.Content ?? "",
                Due = "",
                BookmarkColor = "#ffca4f",
                BookmarkEmoji = "",
                DesktopLeft = note.Left,
                DesktopTop = note.Top,
                DesktopOrder = Math.Max(0, note.OrderIndex),
                Source = DesktopSource,
                UpdatedAt = ToRemoteTime(note.UpdatedAt),
                Deleted = false
            };
        }

        private static AstraNote ToLocalNote(CloudNoteRow row)
        {
            DateTime updatedAt = ParseRemoteTime(row.UpdatedAt);
            return new AstraNote
            {
                Id = row.Id,
                Content = string.IsNullOrWhiteSpace(row.Body) ? row.Title : row.Body,
                IsFloating = row.DesktopLeft.HasValue || row.DesktopTop.HasValue,
                Left = row.DesktopLeft ?? 100,
                Top = row.DesktopTop ?? 100,
                OrderIndex = row.DesktopOrder ?? DateTime.Now.Ticks,
                UpdatedAt = updatedAt
            };
        }

        private static void ApplyRemoteNote(AstraNote note, CloudNoteRow row)
        {
            note.Content = string.IsNullOrWhiteSpace(row.Body) ? row.Title : row.Body;
            note.Left = row.DesktopLeft ?? note.Left;
            note.Top = row.DesktopTop ?? note.Top;
            note.OrderIndex = row.DesktopOrder ?? note.OrderIndex;
            note.UpdatedAt = ParseRemoteTime(row.UpdatedAt);
        }

        private static CloudCalendarEventRow ToCloudEventRow(AstraEvent item)
        {
            CloudConfig config = DataManager.Data.CloudConfig;
            return new CloudCalendarEventRow
            {
                Id = item.Id,
                UserId = config.UserId,
                Date = item.Date.ToString("yyyy-MM-dd"),
                Time = item.Date.TimeOfDay == TimeSpan.Zero ? "" : item.Date.ToString("HH:mm"),
                Title = item.Title ?? "",
                Location = item.Location ?? "",
                Tone = EventTone(item.Type),
                Source = DesktopSource,
                UpdatedAt = ToRemoteTime(item.UpdatedAt),
                Deleted = false
            };
        }

        private static AstraEvent ToLocalEvent(CloudCalendarEventRow row)
        {
            DateTime updatedAt = ParseRemoteTime(row.UpdatedAt);
            return new AstraEvent
            {
                Id = row.Id,
                Title = row.Title,
                Date = ParseEventDate(row.Date, row.Time),
                Type = row.Tone switch
                {
                    "tomato" => "Pomodoro",
                    "star" => "Quan trọng",
                    _ => "Khác"
                },
                Location = row.Location,
                Repeat = "Không lặp",
                UpdatedAt = updatedAt
            };
        }

        private static void ApplyRemoteEvent(AstraEvent item, CloudCalendarEventRow row)
        {
            item.Title = row.Title;
            item.Date = ParseEventDate(row.Date, row.Time);
            item.Location = row.Location;
            item.Type = row.Tone switch
            {
                "tomato" => "Pomodoro",
                "star" => "Quan trọng",
                _ => item.Type
            };
            item.UpdatedAt = ParseRemoteTime(row.UpdatedAt);
        }

        private static CloudUsageDailyRow ToCloudUsageRow(KeyValuePair<string, DailyStat> item)
        {
            CloudConfig config = DataManager.Data.CloudConfig;
            DailyStat stat = item.Value;
            return new CloudUsageDailyRow
            {
                Id = $"usage-{config.UserId}-{item.Key}",
                UserId = config.UserId,
                Date = item.Key,
                DashboardOpens = stat.DashboardOpens,
                NotesCreated = stat.NotesCreated,
                PomodorosStarted = stat.PomodorosStarted,
                PomodorosCompleted = stat.PomodorosCompleted,
                ScreenTimeMinutes = (int)Math.Round(stat.ScreenTimeMinutes),
                TasksCompleted = stat.TasksCompleted,
                UpdatedAt = ToRemoteTime(stat.UpdatedAt),
                Deleted = false
            };
        }

        private static CloudPomodoroSessionRow ToCloudPomodoroRow(PomodoroSession item)
        {
            CloudConfig config = DataManager.Data.CloudConfig;
            return new CloudPomodoroSessionRow
            {
                Id = item.Id,
                UserId = config.UserId,
                Title = item.Title,
                Source = string.IsNullOrWhiteSpace(item.Source) ? DesktopSource : item.Source,
                PlannedMinutes = item.PlannedMinutes,
                StartedAt = ToRemoteTime(item.StartedAt),
                EndedAt = item.EndedAt.HasValue ? ToRemoteTime(item.EndedAt.Value) : null,
                Completed = item.Completed,
                UpdatedAt = ToRemoteTime(item.UpdatedAt),
                Deleted = false
            };
        }

        private static PomodoroSession ToLocalPomodoro(CloudPomodoroSessionRow row)
        {
            return new PomodoroSession
            {
                Id = row.Id,
                Title = row.Title,
                Source = row.Source,
                PlannedMinutes = Math.Clamp(row.PlannedMinutes, 1, 240),
                StartedAt = ParseRemoteTime(row.StartedAt),
                EndedAt = string.IsNullOrWhiteSpace(row.EndedAt) ? null : ParseRemoteTime(row.EndedAt),
                Completed = row.Completed,
                UpdatedAt = ParseRemoteTime(row.UpdatedAt)
            };
        }

        private static void ApplyRemotePomodoro(PomodoroSession item, CloudPomodoroSessionRow row)
        {
            item.Title = row.Title;
            item.Source = row.Source;
            item.PlannedMinutes = Math.Clamp(row.PlannedMinutes, 1, 240);
            item.StartedAt = ParseRemoteTime(row.StartedAt);
            item.EndedAt = string.IsNullOrWhiteSpace(row.EndedAt) ? null : ParseRemoteTime(row.EndedAt);
            item.Completed = row.Completed;
            item.UpdatedAt = ParseRemoteTime(row.UpdatedAt);
        }

        private static DateTime GetItemUpdatedAt(string key)
        {
            return DataManager.Data.CloudConfig.ItemUpdatedAt.TryGetValue(key, out DateTime value)
                ? value
                : DateTime.MinValue;
        }

        private static string TaskLineKey(string date, int index) => $"task-line:{date}:{index}";

        private static string NormalizeTaskDate(string? value)
        {
            string text = (value ?? "").Trim();
            if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out DateTime date))
                return date.ToString("yyyy-MM-dd");

            if (text.Equals("today", StringComparison.OrdinalIgnoreCase) ||
                text.Equals("unscheduled", StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrWhiteSpace(text))
                return DateTime.Now.ToString("yyyy-MM-dd");

            return "";
        }

        private static DateTime ParseEventDate(string date, string time)
        {
            string value = string.IsNullOrWhiteSpace(time) ? date : $"{date} {time}";
            return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out DateTime parsed)
                ? parsed
                : DateTime.Now;
        }

        private static DateTime ParseRemoteTime(string? value)
        {
            if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset parsed))
                return parsed.LocalDateTime;

            return DateTime.MinValue;
        }

        private static string ToRemoteTime(DateTime value)
        {
            DateTime safe = value == DateTime.MinValue ? DateTime.UtcNow : value;
            return safe.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
        }

        private static string NormalizeUrl(string value)
        {
            string trimmed = (value ?? "").Trim();
            return trimmed.EndsWith("/") ? trimmed.TrimEnd('/') : trimmed;
        }

        private static string EventTone(string? type)
        {
            string clean = (type ?? "").Trim();
            if (clean.Contains("Pomodoro", StringComparison.OrdinalIgnoreCase))
                return "tomato";
            if (clean.Contains("Quan", StringComparison.OrdinalIgnoreCase))
                return "star";
            return "ink";
        }

        private class CloudProfileRow
        {
            [JsonPropertyName("id")]
            public string Id { get; set; } = "";

            [JsonPropertyName("email")]
            public string Email { get; set; } = "";

            [JsonPropertyName("display_name")]
            public string DisplayName { get; set; } = "";

            [JsonPropertyName("updated_at")]
            public string UpdatedAt { get; set; } = "";

            [JsonPropertyName("deleted")]
            public bool Deleted { get; set; }
        }

        private class CloudTaskRow
        {
            [JsonPropertyName("id")]
            public string Id { get; set; } = "";

            [JsonPropertyName("user_id")]
            public string UserId { get; set; } = "";

            [JsonPropertyName("title")]
            public string Title { get; set; } = "";

            [JsonPropertyName("due")]
            public string Due { get; set; } = "";

            [JsonPropertyName("done")]
            public bool Done { get; set; }

            [JsonPropertyName("source")]
            public string Source { get; set; } = "";

            [JsonPropertyName("updated_at")]
            public string UpdatedAt { get; set; } = "";

            [JsonPropertyName("deleted")]
            public bool Deleted { get; set; }
        }

        private class CloudNoteRow
        {
            [JsonPropertyName("id")]
            public string Id { get; set; } = "";

            [JsonPropertyName("user_id")]
            public string UserId { get; set; } = "";

            [JsonPropertyName("title")]
            public string Title { get; set; } = "";

            [JsonPropertyName("body")]
            public string Body { get; set; } = "";

            [JsonPropertyName("due")]
            public string Due { get; set; } = "";

            [JsonPropertyName("bookmark_color")]
            public string BookmarkColor { get; set; } = "#ffca4f";

            [JsonPropertyName("bookmark_emoji")]
            public string BookmarkEmoji { get; set; } = "";

            [JsonPropertyName("desktop_left")]
            public double? DesktopLeft { get; set; }

            [JsonPropertyName("desktop_top")]
            public double? DesktopTop { get; set; }

            [JsonPropertyName("desktop_order")]
            public long? DesktopOrder { get; set; }

            [JsonPropertyName("source")]
            public string Source { get; set; } = "";

            [JsonPropertyName("updated_at")]
            public string UpdatedAt { get; set; } = "";

            [JsonPropertyName("deleted")]
            public bool Deleted { get; set; }
        }

        private class CloudCalendarEventRow
        {
            [JsonPropertyName("id")]
            public string Id { get; set; } = "";

            [JsonPropertyName("user_id")]
            public string UserId { get; set; } = "";

            [JsonPropertyName("date")]
            public string Date { get; set; } = "";

            [JsonPropertyName("time")]
            public string Time { get; set; } = "";

            [JsonPropertyName("title")]
            public string Title { get; set; } = "";

            [JsonPropertyName("location")]
            public string Location { get; set; } = "";

            [JsonPropertyName("tone")]
            public string Tone { get; set; } = "ink";

            [JsonPropertyName("source")]
            public string Source { get; set; } = "";

            [JsonPropertyName("updated_at")]
            public string UpdatedAt { get; set; } = "";

            [JsonPropertyName("deleted")]
            public bool Deleted { get; set; }
        }

        private class CloudUsageDailyRow
        {
            [JsonPropertyName("id")]
            public string Id { get; set; } = "";

            [JsonPropertyName("user_id")]
            public string UserId { get; set; } = "";

            [JsonPropertyName("date")]
            public string Date { get; set; } = "";

            [JsonPropertyName("dashboard_opens")]
            public int DashboardOpens { get; set; }

            [JsonPropertyName("notes_created")]
            public int NotesCreated { get; set; }

            [JsonPropertyName("pomodoros_started")]
            public int PomodorosStarted { get; set; }

            [JsonPropertyName("pomodoros_completed")]
            public int PomodorosCompleted { get; set; }

            [JsonPropertyName("screen_time_minutes")]
            public int ScreenTimeMinutes { get; set; }

            [JsonPropertyName("tasks_completed")]
            public int TasksCompleted { get; set; }

            [JsonPropertyName("updated_at")]
            public string UpdatedAt { get; set; } = "";

            [JsonPropertyName("deleted")]
            public bool Deleted { get; set; }
        }

        private class CloudPomodoroSessionRow
        {
            [JsonPropertyName("id")]
            public string Id { get; set; } = "";

            [JsonPropertyName("user_id")]
            public string UserId { get; set; } = "";

            [JsonPropertyName("title")]
            public string Title { get; set; } = "";

            [JsonPropertyName("source")]
            public string Source { get; set; } = "";

            [JsonPropertyName("planned_minutes")]
            public int PlannedMinutes { get; set; }

            [JsonPropertyName("started_at")]
            public string StartedAt { get; set; } = "";

            [JsonPropertyName("ended_at")]
            public string? EndedAt { get; set; }

            [JsonPropertyName("completed")]
            public bool Completed { get; set; }

            [JsonPropertyName("updated_at")]
            public string UpdatedAt { get; set; } = "";

            [JsonPropertyName("deleted")]
            public bool Deleted { get; set; }
        }
    }
}
