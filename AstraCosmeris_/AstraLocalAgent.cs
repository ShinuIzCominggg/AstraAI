using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AstraCosmeris_
{
    public static class AstraLocalAgent
    {
        private static PendingAgentAction? pendingAction;

        private static string Ui(string english, string vietnamese) =>
            DataManager.Data.UiConfig.LanguageCode.Equals("vi", StringComparison.OrdinalIgnoreCase)
                ? vietnamese
                : english;

        private static readonly JsonSerializerOptions ToolJsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        public static string BuildToolSystemPrompt()
        {
            DataManager.NormalizeData();
            DateTime now = DateTime.Now;
            string externalFallback = DataManager.Data.AgentConfig.AllowExternalServiceFallback
                ? "External fallback is allowed only after Astra built-ins are not enough. "
                : "External fallback is disabled unless the user explicitly asks for it. ";
            return
                "[LOCAL ASTRA ECOSYSTEM]\n" +
                $"Current local time: {now:yyyy-MM-dd HH:mm}.\n" +
                "Use Astra built-in tools before suggesting external services. " +
                externalFallback +
                "Think in the active Astra persona before choosing tools. Do not behave like a keyword command parser. " +
                "Never say an action is finished until the local tool result confirms it. " +
                "If a tool requires confirmation, ask naturally in chat and wait for the user to answer okay/yes or cancel/no.\n" +
                "For reminders, timers, Pomodoro, tasks, events, or schedule lookup, return exactly one JSON object and no markdown:\n" +
                "{\"astra_reply\":\"short natural reply\",\"actions\":[{\"tool\":\"add_task\",\"title\":\"task title\",\"date\":\"yyyy-MM-dd\",\"time\":\"HH:mm\"}]}\n" +
                "Available tools:\n" +
                "- add_task: title, date yyyy-MM-dd, optional time HH:mm. Use this for every reminder/timer/Pomodoro so Astra calendar remains the source of truth.\n" +
                "- add_event: title, date yyyy-MM-dd, optional time HH:mm, optional type/location/repeat.\n" +
                "- start_timer: minutes 1-240. Use only when the user asks for a countdown, tomato, focus timer, or Pomodoro.\n" +
                "- read_today_schedule: no arguments. Use when the user asks what is scheduled today.\n" +
                "- open_edge: optional query. Opens Microsoft Edge, or searches the query in Edge when provided. Use only when the user asks to open a browser, Edge, or search the web.\n" +
                "- web_search: query. Opens a web search in Edge/default browser when the user explicitly asks to search the web.\n" +
                "- search_files: query. Searches safe user folders.\n" +
                "- open_file: path or query. Opens only files inside safe user folders.\n" +
                "- read_file: path or query. Reads a short excerpt from safe text/code files only.\n" +
                "- append_file: path or query, content. Requires user confirmation.\n" +
                "- replace_in_file: path or query, find, replace. Requires user confirmation.\n" +
                "- create_text_file: path, content. Requires user confirmation. Use Windows absolute paths or ~/Desktop, ~/Documents, ~/Downloads, ~/source.\n" +
                "- run_command: command, optional working_directory. Requires user confirmation and blocks destructive commands.\n" +
                "- inspect_project: path or query. Summarizes a safe local project folder.\n" +
                "- build_dotnet_project: path or query. Runs dotnet build after chat confirmation.\n" +
                "- list_chat_threads: no arguments. Lists Astra chat threads.\n" +
                "- new_chat_thread: optional title. Creates a new Astra chat thread.\n" +
                "- switch_chat_thread: thread_id or query. Switches the active Astra chat thread.\n" +
                "- search_chat: query. Searches Astra's saved chat threads.\n" +
                "- list_users: no arguments. Lists local Astra user profiles.\n" +
                "- create_user: user_name. Creates a local Astra user profile.\n" +
                "- switch_user: user_name or user_id. Switches the active local Astra user profile.\n" +
                "- summarize_usage: no arguments. Summarizes usage and Pomodoro data Astra has locally.\n" +
                "- suggest_focus_plan: no arguments. Builds a Pomodoro study plan from Astra usage data.\n" +
                "- apply_focus_plan: optional days 1-28. Writes the generated Pomodoro plan into Astra Calendar.\n" +
                "For normal chit chat, answer normally without JSON.";
        }

        public static bool TryHandleLocalMessage(MainWindow parent, string userText, out string reply)
        {
            DataManager.NormalizeData();
            reply = "";

            if (TryHandlePendingActionReply(userText, out reply))
            {
                RecordLocalChat(userText, reply);
                return true;
            }

            if (IsTodayScheduleQuestion(userText))
            {
                reply = BuildTodayScheduleSummary();
                RecordLocalChat(userText, reply);
                return true;
            }

            if (TryParseThreadIntent(userText, out ThreadIntent? threadIntent) && threadIntent != null)
            {
                reply = ExecuteThreadIntent(threadIntent);
                RecordLocalChat(userText, reply);
                return true;
            }

            if (TryParseUserIntent(userText, out UserIntent? userIntent) && userIntent != null)
            {
                reply = ExecuteUserIntent(userIntent);
                RecordLocalChat(userText, reply);
                return true;
            }

            if (IsUsageSummaryQuestion(userText))
            {
                reply = BuildUsageSummaryForChat();
                RecordLocalChat(userText, reply);
                return true;
            }

            if (IsApplyFocusPlanRequest(userText))
            {
                reply = ApplyFocusPlanForChat(7);
                RecordLocalChat(userText, reply);
                return true;
            }

            if (IsFocusPlanRequest(userText))
            {
                reply = BuildFocusPlanForChat();
                RecordLocalChat(userText, reply);
                return true;
            }

            if (TryParsePlainTask(userText, out string taskTitle))
            {
                AddTaskLine(DateTime.Today, taskTitle);
                DataManager.SaveData();
                reply = $"Tớ thêm vào Astra Calendar hôm nay rồi: {taskTitle}";
                RecordLocalChat(userText, reply);
                return true;
            }

            if (TryParseTimedIntent(userText, out TimedIntent? timedIntent) && timedIntent != null)
            {
                reply = ExecuteTimedIntent(parent, timedIntent);
                RecordLocalChat(userText, reply);
                return true;
            }

            if (TryParseBrowserIntent(userText, out BrowserIntent? browserIntent) && browserIntent != null)
            {
                reply = ExecuteBrowserIntent(browserIntent);
                RecordLocalChat(userText, reply);
                return true;
            }

            if (TryParseCreateFileIntent(userText, out CreateFileIntent? createFileIntent) && createFileIntent != null)
            {
                reply = PrepareCreateTextFileForChat(createFileIntent.Path, createFileIntent.Content);
                RecordLocalChat(userText, reply);
                return true;
            }

            if (TryParseAppendFileIntent(userText, out AppendFileIntent? appendFileIntent) && appendFileIntent != null)
            {
                reply = PrepareAppendFileForChat(appendFileIntent.PathOrQuery, appendFileIntent.Content);
                RecordLocalChat(userText, reply);
                return true;
            }

            if (TryParseReplaceFileIntent(userText, out ReplaceFileIntent? replaceFileIntent) && replaceFileIntent != null)
            {
                reply = PrepareReplaceInFileForChat(replaceFileIntent.PathOrQuery, replaceFileIntent.Find, replaceFileIntent.Replace);
                RecordLocalChat(userText, reply);
                return true;
            }

            if (TryParseFileIntent(userText, out FileIntent? fileIntent) && fileIntent != null)
            {
                reply = ExecuteFileIntent(fileIntent);
                RecordLocalChat(userText, reply);
                return true;
            }

            if (TryParseCommandIntent(userText, out string command))
            {
                reply = PrepareRunCommandForChat(command, null);
                RecordLocalChat(userText, reply);
                return true;
            }

            if (TryParseProjectIntent(userText, out ProjectIntent? projectIntent) && projectIntent != null)
            {
                reply = ExecuteProjectIntent(projectIntent);
                RecordLocalChat(userText, reply);
                return true;
            }

            return false;
        }

        public static bool TryHandleImmediateLocalMessage(MainWindow parent, string userText, out string reply)
        {
            DataManager.NormalizeData();
            reply = "";

            if (TryHandlePendingActionReply(userText, out reply))
            {
                RecordLocalChat(userText, reply);
                return true;
            }

            return false;
        }

        public static bool TryExecuteToolProtocolReply(MainWindow parent, string rawReply, out string finalReply)
        {
            finalReply = rawReply;

            if (!TryExtractToolEnvelope(rawReply, out ToolEnvelope? envelope) || envelope == null || envelope.Actions.Count == 0)
                return false;

            DataManager.NormalizeData();
            var notes = new List<string>();
            string? scheduleReply = null;

            foreach (ToolAction action in envelope.Actions)
            {
                string tool = (action.Tool ?? "").Trim().ToLowerInvariant();
                switch (tool)
                {
                    case "add_task":
                        if (TryResolveActionDateTime(action, out DateTime taskAt))
                        {
                            string title = CleanTitle(action.Title, "Task");
                            string line = string.IsNullOrWhiteSpace(action.Time)
                                ? title
                                : $"[{taskAt:HH:mm}] {title}";
                            AddTaskLine(taskAt.Date, line);
                            if (!string.IsNullOrWhiteSpace(action.Time))
                                notes.Add(AstraReminderScheduler.Schedule("Astra reminder", title, taskAt, "task"));
                            notes.Add($"task {title}");
                        }
                        break;

                    case "add_event":
                        if (TryResolveActionDateTime(action, out DateTime eventAt))
                        {
                            var astraEvent = new AstraEvent
                            {
                                Title = CleanTitle(action.Title, "Event"),
                                Date = eventAt,
                                Location = action.Location ?? ""
                            };

                            if (!string.IsNullOrWhiteSpace(action.Type))
                                astraEvent.Type = action.Type!;
                            if (!string.IsNullOrWhiteSpace(action.Repeat))
                                astraEvent.Repeat = action.Repeat!;

                            DataManager.Data.Events.Add(astraEvent);
                            if (!string.IsNullOrWhiteSpace(action.Time))
                                notes.Add(AstraReminderScheduler.Schedule("Astra event", astraEvent.Title, eventAt, "event"));
                            notes.Add($"event {CleanTitle(action.Title, "Event")}");
                        }
                        break;

                    case "start_timer":
                        int minutes = Math.Clamp(action.Minutes ?? 25, 1, 240);
                        notes.Add(ScheduleTimer(parent, minutes, CleanTitle(action.Title, "Pomodoro focus session"), respectAgentSetting: true));
                        break;

                    case "read_today_schedule":
                        scheduleReply = BuildTodayScheduleSummary();
                        break;

                    case "open_edge":
                        notes.Add(OpenEdgeForChat(action.Query ?? action.Title ?? action.Content ?? ""));
                        break;

                    case "web_search":
                        notes.Add(SearchWebForChat(action.Query ?? action.Title ?? action.Content ?? ""));
                        break;

                    case "search_files":
                        notes.Add(SearchFilesForChat(action.Query ?? action.Title ?? action.Path ?? ""));
                        break;

                    case "open_file":
                        notes.Add(OpenFileForChat(action.Path ?? action.Query ?? action.Title ?? ""));
                        break;

                    case "read_file":
                        notes.Add(ReadFileForChat(action.Path ?? action.Query ?? action.Title ?? ""));
                        break;

                    case "append_file":
                        notes.Add(PrepareAppendFileForChat(action.Path ?? action.Query ?? action.Title ?? "", action.Content ?? ""));
                        break;

                    case "replace_in_file":
                        notes.Add(PrepareReplaceInFileForChat(action.Path ?? action.Query ?? action.Title ?? "", action.Find ?? "", action.Replace ?? ""));
                        break;

                    case "create_text_file":
                        notes.Add(PrepareCreateTextFileForChat(action.Path ?? action.Title ?? "", action.Content ?? ""));
                        break;

                    case "run_command":
                        notes.Add(PrepareRunCommandForChat(action.Command ?? action.Content ?? "", action.WorkingDirectory));
                        break;

                    case "inspect_project":
                        notes.Add(InspectProjectForChat(action.Path ?? action.Query ?? action.Title ?? ""));
                        break;

                    case "build_dotnet_project":
                        notes.Add(PrepareBuildDotnetProjectForChat(action.Path ?? action.Query ?? action.Title ?? ""));
                        break;

                    case "list_chat_threads":
                        notes.Add(ListChatThreadsForChat());
                        break;

                    case "new_chat_thread":
                        notes.Add(NewChatThreadForChat(action.Title ?? "Astra Chat"));
                        break;

                    case "switch_chat_thread":
                        notes.Add(SwitchChatThreadForChat(action.ThreadId ?? action.Query ?? action.Title ?? ""));
                        break;

                    case "search_chat":
                        notes.Add(SearchChatForChat(action.Query ?? action.Title ?? ""));
                        break;

                    case "list_users":
                        notes.Add(ListUsersForChat());
                        break;

                    case "create_user":
                        notes.Add(CreateUserForChat(action.UserName ?? action.Title ?? ""));
                        break;

                    case "switch_user":
                        notes.Add(SwitchUserForChat(action.UserId ?? action.UserName ?? action.Query ?? action.Title ?? ""));
                        break;

                    case "summarize_usage":
                        notes.Add(BuildUsageSummaryForChat());
                        break;

                    case "suggest_focus_plan":
                        notes.Add(BuildFocusPlanForChat());
                        break;

                    case "apply_focus_plan":
                        notes.Add(ApplyFocusPlanForChat(action.Days ?? 7));
                        break;
                }
            }

            DataManager.SaveData();

            if (!string.IsNullOrWhiteSpace(scheduleReply))
            {
                finalReply = scheduleReply;
            }
            else if (notes.Count > 0)
            {
                finalReply = string.Join(Environment.NewLine + Environment.NewLine, notes);
            }
            else if (!string.IsNullOrWhiteSpace(envelope.AstraReply))
            {
                finalReply = envelope.AstraReply!;
            }

            return true;
        }

        public static string ScheduleTimerFromCommand(MainWindow parent, int minutes)
        {
            DataManager.NormalizeData();
            return ScheduleTimer(parent, Math.Clamp(minutes, 1, 240), "Timer", respectAgentSetting: false);
        }

        private static string ExecuteTimedIntent(MainWindow parent, TimedIntent intent)
        {
            if (intent.Kind == TimedIntentKind.Timer)
            {
                int minutes = Math.Clamp(intent.DurationMinutes ?? 25, 1, 240);
                return ScheduleTimer(parent, minutes, intent.Title, respectAgentSetting: true);
            }

            string line = $"[{intent.DueAt:HH:mm}] {CleanTitle(intent.Title, "Reminder")}";
            AddTaskLine(intent.DueAt.Date, line);
            string scheduleNote = AstraReminderScheduler.Schedule("Astra reminder", CleanTitle(intent.Title, "Reminder"), intent.DueAt, "reminder");
            DataManager.SaveData();
            return Ui(
                $"Added to Astra Calendar: {CleanTitle(intent.Title, "Reminder")} at {intent.DueAt:HH:mm}.\n{scheduleNote}",
                $"Tớ đã thêm vào Astra Calendar: {CleanTitle(intent.Title, "Reminder")} lúc {intent.DueAt:HH:mm}.\n{scheduleNote}");
        }

        private static string ScheduleTimer(MainWindow parent, int minutes, string title, bool respectAgentSetting)
        {
            DateTime start = DateTime.Now;
            DateTime end = start.AddMinutes(minutes);
            string safeTitle = CleanTitle(title, "Timer");
            bool spawnTimer = !respectAgentSetting || DataManager.Data.AgentConfig.SpawnTomatoForChatTimers;
            string sessionId = DataManager.StartPomodoroSession(safeTitle, minutes, respectAgentSetting ? "chat" : "command");
            string scheduleNote = AstraReminderScheduler.Schedule("Astra timer", $"{safeTitle} ends at {end:HH:mm}.", end, "timer");

            if (spawnTimer)
            {
                AddTaskLine(DateTime.Today, $"{safeTitle} ({start:HH:mm}-{end:HH:mm}, {minutes}m)");
                DataManager.SaveData();
                new TomatoTimerWindow(minutes, 0, null, parent, sessionId).Show();
                return Ui(
                    $"Added a {minutes}-minute timer to Astra Calendar and opened the tomato timer.\n{scheduleNote}",
                    $"Tớ đã thêm vào Astra Calendar và mở timer cà chua {minutes} phút rồi.\n{scheduleNote}");
            }

            AddTaskLine(end.Date, $"[{end:HH:mm}] {safeTitle}");
            DataManager.SaveData();
            return Ui(
                $"Added the timer to Astra Calendar for {end:HH:mm}. Automatic tomato timers are disabled in Agent Settings.\n{scheduleNote}",
                $"Tớ đã thêm vào Astra Calendar lúc {end:HH:mm}. Cài đặt Agent đang tắt tự mở cà chua.\n{scheduleNote}");
        }

        private static bool TryParseTimedIntent(string input, out TimedIntent? intent)
        {
            intent = null;
            string normalized = NormalizeForIntent(input);
            bool isReminder = ContainsAny(normalized, "remind", "reminder", "nhac", "bao toi", "bao minh");
            bool isTimer = ContainsAny(normalized, "timer", "pomodoro", "tomato", "dong ho", "hen gio", "focus", "tap trung", "dem nguoc");

            if (!isReminder && !isTimer)
                return false;

            if (TryParseRelativeMinutes(normalized, out int minutes))
            {
                intent = new TimedIntent
                {
                    Kind = isTimer ? TimedIntentKind.Timer : TimedIntentKind.Reminder,
                    DueAt = DateTime.Now.AddMinutes(minutes),
                    DurationMinutes = minutes,
                    Title = isTimer ? ExtractTimerTitle(input) : ExtractReminderTitle(input)
                };
                return true;
            }

            if (TryParseAbsoluteTime(normalized, out DateTime dueAt))
            {
                intent = new TimedIntent
                {
                    Kind = TimedIntentKind.Reminder,
                    DueAt = dueAt,
                    Title = ExtractReminderTitle(input)
                };
                return true;
            }

            if (isTimer)
            {
                intent = new TimedIntent
                {
                    Kind = TimedIntentKind.Timer,
                    DueAt = DateTime.Now.AddMinutes(25),
                    DurationMinutes = 25,
                    Title = ExtractTimerTitle(input)
                };
                return true;
            }

            return false;
        }

        private static bool TryParseBrowserIntent(string input, out BrowserIntent? intent)
        {
            intent = null;
            string normalized = NormalizeForIntent(input).Trim();
            if (ContainsAny(normalized, "search file", "find file", "search chat", "find chat", "tim file", "tim chat"))
                return false;

            bool asksForEdge = ContainsAny(normalized, "open edge", "microsoft edge", "mo edge", "open browser", "mo trinh duyet");
            if (asksForEdge)
            {
                string query = ExtractBrowserQuery(input);
                intent = string.IsNullOrWhiteSpace(query)
                    ? new BrowserIntent(BrowserIntentKind.OpenEdge, "")
                    : new BrowserIntent(BrowserIntentKind.SearchWeb, query);
                return true;
            }

            bool asksForSearch =
                normalized.StartsWith("search ", StringComparison.OrdinalIgnoreCase) ||
                normalized.StartsWith("google ", StringComparison.OrdinalIgnoreCase) ||
                normalized.StartsWith("look up ", StringComparison.OrdinalIgnoreCase) ||
                ContainsAny(normalized, "search web", "web search", "google search", "tim google", "tim kiem google", "tim kiem web");

            if (!asksForSearch)
                return false;

            string searchQuery = ExtractBrowserQuery(input);
            if (string.IsNullOrWhiteSpace(searchQuery))
                return false;

            intent = new BrowserIntent(BrowserIntentKind.SearchWeb, searchQuery);
            return true;
        }

        private static string ExecuteBrowserIntent(BrowserIntent intent)
        {
            return intent.Kind switch
            {
                BrowserIntentKind.OpenEdge => OpenEdgeForChat(intent.Query),
                BrowserIntentKind.SearchWeb => SearchWebForChat(intent.Query),
                _ => "Astra does not know that browser action yet."
            };
        }

        private static string OpenEdgeForChat(string query)
        {
            if (!string.IsNullOrWhiteSpace(query))
                return SearchWebForChat(query);

            if (TryStartShellTarget("msedge"))
            {
                DataManager.AddAgentJob("browser", "Opened Microsoft Edge", "completed", "msedge");
                return "Tớ đã mở Microsoft Edge rồi.";
            }

            DataManager.AddAgentJob("browser", "Could not open Microsoft Edge", "failed", "msedge");
            return "Tớ chưa mở được Microsoft Edge. Có thể Edge không có trong PATH của Windows.";
        }

        private static string SearchWebForChat(string query)
        {
            string clean = CleanTitle(query, "");
            if (string.IsNullOrWhiteSpace(clean))
                return OpenEdgeForChat("");

            string url = $"https://www.google.com/search?q={Uri.EscapeDataString(clean)}";
            if (TryStartShellTarget("msedge", url) || TryStartShellTarget(url))
            {
                DataManager.AddAgentJob("browser", $"Opened web search for {clean}", "completed", url);
                return $"Tớ đã mở Edge để tìm: {clean}";
            }

            DataManager.AddAgentJob("browser", $"Could not open web search for {clean}", "failed", url);
            return "Tớ chưa mở được trình duyệt để tìm kiếm.";
        }

        private static bool TryStartShellTarget(string target, string? arguments = null)
        {
            try
            {
                var startInfo = new ProcessStartInfo(target)
                {
                    UseShellExecute = true
                };

                if (!string.IsNullOrWhiteSpace(arguments))
                    startInfo.Arguments = arguments;

                Process.Start(startInfo);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryParsePlainTask(string input, out string title)
        {
            title = "";
            string normalized = NormalizeForIntent(input);
            if (!normalized.StartsWith("add task ") &&
                !normalized.StartsWith("new task ") &&
                !normalized.StartsWith("tao task ") &&
                !normalized.StartsWith("them task ") &&
                !normalized.StartsWith("them viec "))
            {
                return false;
            }

            title = Regex.Replace(input, @"(?i)^\s*(add|new|create|tao|them)\s+(task|viec|cong viec)\s*", "").Trim();
            title = CleanTitle(title, "Task");
            return true;
        }

        private static bool IsTodayScheduleQuestion(string input)
        {
            string normalized = NormalizeForIntent(input);
            return normalized.Contains("what do i have today") ||
                   normalized.Contains("today schedule") ||
                   normalized.Contains("schedule today") ||
                   normalized.Contains("lich hom nay") ||
                   normalized.Contains("hom nay co gi") ||
                   normalized.Contains("cong viec hom nay") ||
                   normalized.Contains("viec hom nay");
        }

        private static bool TryParseThreadIntent(string input, out ThreadIntent? intent)
        {
            intent = null;
            string normalized = NormalizeForIntent(input);

            if (ContainsAny(normalized, "new chat", "new thread", "start chat", "tao chat", "chat moi", "cuoc tro chuyen moi"))
            {
                intent = new ThreadIntent(ThreadIntentKind.New, ExtractThreadQuery(input));
                return true;
            }

            if (ContainsAny(normalized, "list chats", "list threads", "show chats", "chat threads", "danh sach chat"))
            {
                intent = new ThreadIntent(ThreadIntentKind.List, "");
                return true;
            }

            if (ContainsAny(normalized, "switch chat", "switch thread", "open chat thread", "chuyen chat"))
            {
                intent = new ThreadIntent(ThreadIntentKind.Switch, ExtractThreadQuery(input));
                return true;
            }

            if (ContainsAny(normalized, "search chat", "find chat", "tim trong chat", "tim chat"))
            {
                intent = new ThreadIntent(ThreadIntentKind.Search, ExtractThreadQuery(input));
                return true;
            }

            return false;
        }

        private static string ExecuteThreadIntent(ThreadIntent intent)
        {
            return intent.Kind switch
            {
                ThreadIntentKind.New => NewChatThreadForChat(intent.Query),
                ThreadIntentKind.List => ListChatThreadsForChat(),
                ThreadIntentKind.Switch => SwitchChatThreadForChat(intent.Query),
                ThreadIntentKind.Search => SearchChatForChat(intent.Query),
                _ => "Astra does not know that chat thread action yet."
            };
        }

        private static string NewChatThreadForChat(string title)
        {
            AstraChatThread thread = DataManager.CreateChatThread(CleanTitle(title, "Astra Chat"));
            return $"Tớ mở cuộc trò chuyện mới với Astra rồi: {thread.Title}";
        }

        private static string ListChatThreadsForChat()
        {
            DataManager.NormalizeData();
            var threads = DataManager.Data.ChatThreads
                .OrderByDescending(t => t.UpdatedAt)
                .Take(12)
                .Select((thread, index) =>
                {
                    string marker = thread.Id == DataManager.Data.CurrentChatThreadId ? "*" : " ";
                    return $"{marker} {index + 1}. {thread.Title} ({thread.UpdatedAt:g}) [{thread.Id[..8]}]";
                })
                .ToList();

            return threads.Count == 0
                ? "Chưa có lịch sử chat Astra nào."
                : "Lịch sử chat với Astra:\n" + string.Join(Environment.NewLine, threads);
        }

        private static string SwitchChatThreadForChat(string query)
        {
            DataManager.NormalizeData();
            string clean = CleanTitle(query, "");
            if (string.IsNullOrWhiteSpace(clean))
                return ListChatThreadsForChat();

            AstraChatThread? match = null;
            if (int.TryParse(clean, out int index))
            {
                match = DataManager.Data.ChatThreads
                    .OrderByDescending(t => t.UpdatedAt)
                    .Skip(Math.Max(0, index - 1))
                    .FirstOrDefault();
            }

            match ??= DataManager.Data.ChatThreads.FirstOrDefault(t => t.Id.StartsWith(clean, StringComparison.OrdinalIgnoreCase));
            match ??= DataManager.Data.ChatThreads
                .OrderByDescending(t => t.UpdatedAt)
                .FirstOrDefault(t => t.Title.Contains(clean, StringComparison.OrdinalIgnoreCase));

            if (match == null)
                return $"Tớ chưa tìm thấy lịch sử chat khớp với: {clean}";

            DataManager.SwitchChatThread(match.Id);
            return $"Tớ đã chuyển sang lịch sử chat: {match.Title}";
        }

        private static string SearchChatForChat(string query)
        {
            string clean = CleanTitle(query, "");
            if (clean.Length < 2)
                return "Cậu muốn tớ tìm gì trong lịch sử chat?";

            var matches = DataManager.SearchChatMessages(clean, 10);
            if (matches.Count == 0)
                return $"Tớ chưa tìm thấy tin nhắn đã lưu nào khớp với: {clean}";

            var lines = matches.Select(m => $"{m.CreatedAt:g} {m.Role}: {TrimForChat(m.Content, 300)}");
            return "Kết quả tìm trong chat:\n" + string.Join(Environment.NewLine + Environment.NewLine, lines);
        }

        private static bool TryParseUserIntent(string input, out UserIntent? intent)
        {
            intent = null;
            string normalized = NormalizeForIntent(input);

            if (ContainsAny(normalized, "list users", "show users", "local profiles", "danh sach user"))
            {
                intent = new UserIntent(UserIntentKind.List, "");
                return true;
            }

            if (ContainsAny(normalized, "create user", "new user", "create profile", "new profile", "tao user", "tao profile"))
            {
                intent = new UserIntent(UserIntentKind.Create, ExtractUserQuery(input));
                return true;
            }

            if (ContainsAny(normalized, "switch user", "switch profile", "chuyen user", "doi user"))
            {
                intent = new UserIntent(UserIntentKind.Switch, ExtractUserQuery(input));
                return true;
            }

            return false;
        }

        private static string ExecuteUserIntent(UserIntent intent)
        {
            return intent.Kind switch
            {
                UserIntentKind.List => ListUsersForChat(),
                UserIntentKind.Create => CreateUserForChat(intent.Query),
                UserIntentKind.Switch => SwitchUserForChat(intent.Query),
                _ => "Astra does not know that user-profile action yet."
            };
        }

        private static string ListUsersForChat()
        {
            DataManager.NormalizeData();
            var users = DataManager.Data.UserProfiles
                .OrderByDescending(u => u.LastActiveAt)
                .Select((user, index) =>
                {
                    string marker = user.Id == DataManager.Data.CurrentUserId ? "*" : " ";
                    return $"{marker} {index + 1}. {user.DisplayName} ({user.LastActiveAt:g}) [{user.Id[..8]}]";
                });

            return "Người dùng cục bộ của Astra:\n" + string.Join(Environment.NewLine, users);
        }

        private static string CreateUserForChat(string name)
        {
            DataManager.NormalizeData();
            string clean = CleanTitle(name, "User");
            if (clean.Length > 40) clean = clean[..40];

            var user = new AstraUserProfile
            {
                DisplayName = clean,
                CreatedAt = DateTime.Now,
                LastActiveAt = DateTime.Now
            };

            DataManager.Data.UserProfiles.Add(user);
            DataManager.Data.CurrentUserId = user.Id;
            DataManager.SaveData();
            return $"Tớ đã tạo và chuyển sang người dùng cục bộ: {user.DisplayName}";
        }

        private static string SwitchUserForChat(string query)
        {
            DataManager.NormalizeData();
            string clean = CleanTitle(query, "");
            if (string.IsNullOrWhiteSpace(clean))
                return ListUsersForChat();

            AstraUserProfile? match = null;
            if (int.TryParse(clean, out int index))
            {
                match = DataManager.Data.UserProfiles
                    .OrderByDescending(u => u.LastActiveAt)
                    .Skip(Math.Max(0, index - 1))
                    .FirstOrDefault();
            }

            match ??= DataManager.Data.UserProfiles.FirstOrDefault(u => u.Id.StartsWith(clean, StringComparison.OrdinalIgnoreCase));
            match ??= DataManager.Data.UserProfiles.FirstOrDefault(u => u.DisplayName.Contains(clean, StringComparison.OrdinalIgnoreCase));

            if (match == null)
                return $"Tớ chưa tìm thấy người dùng cục bộ khớp với: {clean}";

            match.LastActiveAt = DateTime.Now;
            DataManager.Data.CurrentUserId = match.Id;
            DataManager.SaveData();
            return $"Tớ đã chuyển người dùng cục bộ sang: {match.DisplayName}";
        }

        private static bool IsUsageSummaryQuestion(string input)
        {
            string normalized = NormalizeForIntent(input);
            return ContainsAny(normalized, "usage summary", "usage stats", "thong ke su dung", "tan suat su dung", "pomodoro stats", "focus stats");
        }

        private static bool IsFocusPlanRequest(string input)
        {
            string normalized = NormalizeForIntent(input);
            return ContainsAny(normalized, "focus plan", "study plan", "pomodoro plan", "ke hoach hoc", "ke hoach pomodoro");
        }

        private static bool IsApplyFocusPlanRequest(string input)
        {
            string normalized = NormalizeForIntent(input);
            return ContainsAny(normalized, "apply focus plan", "schedule focus plan", "apply pomodoro plan", "len lich pomodoro", "ap dung ke hoach");
        }

        private static string BuildUsageSummaryForChat()
        {
            DataManager.NormalizeData();
            DateTime cutoff = DateTime.Today.AddDays(-13);
            var recentStats = DataManager.Data.Stats
                .Where(kvp => DateTime.TryParse(kvp.Key, out DateTime day) && day >= cutoff)
                .OrderBy(kvp => kvp.Key)
                .ToList();

            int completed = recentStats.Sum(kvp => kvp.Value.PomodorosCompleted);
            int started = recentStats.Sum(kvp => kvp.Value.PomodorosStarted);
            int tasksDone = recentStats.Sum(kvp => kvp.Value.TasksCompleted);
            double screenMinutes = recentStats.Sum(kvp => kvp.Value.ScreenTimeMinutes);

            var sessions = DataManager.Data.PomodoroSessions
                .Where(s => s.StartedAt >= cutoff)
                .OrderByDescending(s => s.StartedAt)
                .ToList();

            string bestHour = sessions.Count == 0
                ? "chưa đủ dữ liệu"
                : sessions.GroupBy(s => s.StartedAt.Hour).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key.ToString("00") + ":00";

            return
                "Tóm tắt sử dụng Astra (14 ngày gần nhất):\n" +
                $"- Pomodoro đã bắt đầu: {started}, hoàn thành: {completed}\n" +
                $"- Task đã đánh dấu xong: {tasksDone}\n" +
                $"- Thời gian Astra hiển thị: {screenMinutes:0.0} phút\n" +
                $"- Khung giờ tập trung thường gặp: {bestHour}";
        }

        private static string BuildFocusPlanForChat()
        {
            FocusPlan plan = DataManager.BuildFocusPlanFromUsage();
            string weekdays = plan.WeekdayHints.Count == 0 ? "chưa đủ dữ liệu theo ngày" : string.Join(", ", plan.WeekdayHints);
            return
                $"{plan.Summary}\n" +
                $"Kế hoạch gợi ý: Pomodoro {plan.SuggestedWorkMinutes}/{plan.SuggestedBreakMinutes}, khoảng {plan.PreferredStartHour:00}:00-{plan.PreferredEndHour:00}:00.\n" +
                $"Ngày có dữ liệu: {weekdays}\n" +
                "Nếu muốn tớ ghi kế hoạch này vào Astra Calendar, cậu nhắn \"áp dụng kế hoạch\".";
        }

        private static string ApplyFocusPlanForChat(int days)
        {
            FocusPlan plan = DataManager.BuildFocusPlanFromUsage();
            days = Math.Clamp(days, 1, 28);
            int count = 0;
            var notes = new List<string>();

            for (int offset = 1; offset <= days; offset++)
            {
                DateTime dueAt = DateTime.Today.AddDays(offset).AddHours(plan.PreferredStartHour);
                string title = $"Pomodoro focus plan ({plan.SuggestedWorkMinutes}/{plan.SuggestedBreakMinutes})";
                AddTaskLine(dueAt.Date, $"[{dueAt:HH:mm}] {title}");
                notes.Add(AstraReminderScheduler.Schedule("Astra focus plan", title, dueAt, "focus_plan"));
                count++;
            }

            DataManager.SaveData();
            string scheduleNote = string.Join(Environment.NewLine, notes.Distinct().Take(3));
            return $"Tớ đã áp dụng kế hoạch tập trung cho {count} ngày tới trong Calendar.\n{scheduleNote}";
        }

        private static bool TryHandlePendingActionReply(string input, out string reply)
        {
            reply = "";
            if (pendingAction == null)
                return false;

            if (IsConfirmation(input))
            {
                PendingAgentAction action = pendingAction;
                pendingAction = null;
                reply = action.Execute();
                return true;
            }

            if (IsCancellation(input))
            {
                string description = pendingAction.Description;
                pendingAction = null;
                reply = $"Ừm, tớ dừng việc đó lại rồi: {description}.";
                return true;
            }

            return false;
        }

        private static bool IsConfirmation(string input)
        {
            string normalized = NormalizeForIntent(input).Trim();
            string[] confirmations =
            {
                "ok", "okay", "yes", "yep", "yeah", "sure", "do it", "go ahead",
                "confirm", "approved", "approve", "dong y", "duoc", "lam di",
                "cu lam", "tien hanh", "xac nhan", "oke", "oki"
            };

            return confirmations.Any(c => normalized == c || normalized.StartsWith(c + " "));
        }

        private static bool IsCancellation(string input)
        {
            string normalized = NormalizeForIntent(input).Trim();
            string[] cancellations =
            {
                "no", "nope", "cancel", "stop", "dont", "do not", "nevermind",
                "thoi", "huy", "dung", "khong", "bo qua"
            };

            return cancellations.Any(c => normalized == c || normalized.StartsWith(c + " "));
        }

        private static string ConfirmOrExecute(string description, string prompt, Func<string> execute, bool askFirst)
        {
            if (!askFirst)
                return execute();

            pendingAction = new PendingAgentAction(description, prompt, execute);
            return pendingAction.Prompt;
        }

        private static bool TryParseCreateFileIntent(string input, out CreateFileIntent? intent)
        {
            intent = null;
            string normalized = NormalizeForIntent(input);
            if (!ContainsAny(normalized, "create file", "make file", "new file", "tao file", "tao mot file"))
                return false;

            Match pathMatch = Regex.Match(input, @"(?i)[""']?(?<path>(?:[A-Za-z]:\\|~[\\/]|%USERPROFILE%[\\/]|Downloads[\\/]|Desktop[\\/]|Documents[\\/]|source[\\/])[^""'\r\n]+?\.[A-Za-z0-9]{1,12})[""']?");
            if (pathMatch.Success)
            {
                intent = new CreateFileIntent(pathMatch.Groups["path"].Value.Trim(), ExtractCreateFileContent(input));
                return true;
            }

            Match fileMatch = Regex.Match(input, @"(?i)(?:file|tệp|tep)\s+[""']?(?<name>[A-Za-z0-9 _.-]+\.[A-Za-z0-9]{1,12})[""']?");
            if (!fileMatch.Success)
                fileMatch = Regex.Match(input, @"[""']?(?<name>[A-Za-z0-9 _.-]+\.[A-Za-z0-9]{1,12})[""']?");
            if (!fileMatch.Success)
                return false;

            string fileName = Path.GetFileName(fileMatch.Groups["name"].Value.Trim());
            if (string.IsNullOrWhiteSpace(fileName))
                return false;

            string directory = ResolveMentionedDirectory(input);
            string content = ExtractCreateFileContent(input);
            intent = new CreateFileIntent(Path.Combine(directory, fileName), content);
            return true;
        }

        private static bool TryParseAppendFileIntent(string input, out AppendFileIntent? intent)
        {
            intent = null;
            string normalized = NormalizeForIntent(input);
            if (!ContainsAny(normalized, "append", "add to file", "write to file", "them vao file", "ghi them", "them noi dung"))
                return false;

            Match match = Regex.Match(input, @"(?i)\b(?:append|add|write)\s+(?<content>.+?)\s+(?:to|into)\s+(?:file\s+)?[""']?(?<path>[^""']+\.[A-Za-z0-9]{1,12})[""']?\s*$");
            if (!match.Success)
                match = Regex.Match(input, @"(?i)(?:thêm|them|ghi thêm|ghi them)\s+(?:nội dung|noi dung)?\s*[""']?(?<content>.+?)[""']?\s+(?:vào|vao|to)\s+(?:file\s+)?[""']?(?<path>[^""']+\.[A-Za-z0-9]{1,12})[""']?\s*$");
            if (!match.Success)
                return false;

            string content = match.Groups["content"].Value.Trim().Trim('"', '\'');
            string path = match.Groups["path"].Value.Trim();
            if (string.IsNullOrWhiteSpace(content) || string.IsNullOrWhiteSpace(path))
                return false;

            intent = new AppendFileIntent(path, content);
            return true;
        }

        private static bool TryParseReplaceFileIntent(string input, out ReplaceFileIntent? intent)
        {
            intent = null;
            string normalized = NormalizeForIntent(input);
            if (!ContainsAny(normalized, "replace", "thay", "sua trong file"))
                return false;

            Match match = Regex.Match(input, @"(?i)\breplace\s+[""']?(?<find>.+?)[""']?\s+with\s+[""']?(?<replace>.+?)[""']?\s+in\s+(?:file\s+)?[""']?(?<path>[^""']+\.[A-Za-z0-9]{1,12})[""']?\s*$");
            if (!match.Success)
                match = Regex.Match(input, @"(?i)(?:thay|sửa|sua)\s+[""']?(?<find>.+?)[""']?\s+(?:bằng|bang|thanh|to|with)\s+[""']?(?<replace>.+?)[""']?\s+(?:trong|in)\s+(?:file\s+)?[""']?(?<path>[^""']+\.[A-Za-z0-9]{1,12})[""']?\s*$");
            if (!match.Success)
                return false;

            string find = match.Groups["find"].Value.Trim().Trim('"', '\'');
            string replace = match.Groups["replace"].Value.Trim().Trim('"', '\'');
            string path = match.Groups["path"].Value.Trim();
            if (string.IsNullOrWhiteSpace(find) || string.IsNullOrWhiteSpace(path))
                return false;

            intent = new ReplaceFileIntent(path, find, replace);
            return true;
        }

        private static bool TryParseFileIntent(string input, out FileIntent? intent)
        {
            intent = null;
            string normalized = NormalizeForIntent(input);

            if (ContainsAny(normalized, "read file", "read this file", "show file", "noi dung file", "doc file"))
            {
                intent = new FileIntent(FileIntentKind.Read, ExtractFileQuery(input));
                return true;
            }

            if (ContainsAny(normalized, "open file", "open folder", "mo file", "mo folder", "mo thu muc"))
            {
                intent = new FileIntent(FileIntentKind.Open, ExtractFileQuery(input));
                return true;
            }

            if (ContainsAny(normalized, "find file", "search file", "tim file", "kiem file"))
            {
                intent = new FileIntent(FileIntentKind.Search, ExtractFileQuery(input));
                return true;
            }

            return false;
        }

        private static string ResolveMentionedDirectory(string input)
        {
            string normalized = NormalizeForIntent(input);
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            if (normalized.Contains("~/downloads") || normalized.Contains("download"))
                return Path.Combine(userProfile, "Downloads");
            if (normalized.Contains("~/desktop") || normalized.Contains("desktop") || normalized.Contains("man hinh"))
                return Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            if (normalized.Contains("~/documents") || normalized.Contains("documents") || normalized.Contains("tai lieu"))
                return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (normalized.Contains("~/source") || normalized.Contains("source"))
                return Path.Combine(userProfile, "source");

            return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        }

        private static string ExtractCreateFileContent(string input)
        {
            string[] markers =
            {
                " with content ",
                " content ",
                " nội dung ",
                " noi dung ",
                " chứa ",
                " chua "
            };

            foreach (string marker in markers)
            {
                int index = CultureInfo.InvariantCulture.CompareInfo.IndexOf(input, marker, CompareOptions.IgnoreCase);
                if (index >= 0)
                    return input[(index + marker.Length)..].Trim().Trim('"', '\'');
            }

            return "";
        }

        private static bool TryParseCommandIntent(string input, out string command)
        {
            command = "";
            string normalized = NormalizeForIntent(input);
            if (!normalized.StartsWith("run command ") &&
                !normalized.StartsWith("execute command ") &&
                !normalized.StartsWith("terminal ") &&
                !normalized.StartsWith("powershell "))
            {
                return false;
            }

            command = Regex.Replace(input, @"(?i)^\s*(run command|execute command|terminal|powershell)\s*", "").Trim();
            return command.Length > 0;
        }

        private static bool TryParseProjectIntent(string input, out ProjectIntent? intent)
        {
            intent = null;
            string normalized = NormalizeForIntent(input);

            if (ContainsAny(normalized, "inspect project", "summarize project", "scan project", "xem project", "doc project"))
            {
                intent = new ProjectIntent(ProjectIntentKind.Inspect, ExtractProjectQuery(input));
                return true;
            }

            if (ContainsAny(normalized, "build project", "build dotnet", "dotnet build", "compile project"))
            {
                intent = new ProjectIntent(ProjectIntentKind.BuildDotnet, ExtractProjectQuery(input));
                return true;
            }

            return false;
        }

        private static string ExecuteProjectIntent(ProjectIntent intent)
        {
            return intent.Kind switch
            {
                ProjectIntentKind.Inspect => InspectProjectForChat(intent.Query),
                ProjectIntentKind.BuildDotnet => PrepareBuildDotnetProjectForChat(intent.Query),
                _ => "Astra does not know how to handle that project action yet."
            };
        }

        private static string ExecuteFileIntent(FileIntent intent)
        {
            return intent.Kind switch
            {
                FileIntentKind.Search => SearchFilesForChat(intent.Query),
                FileIntentKind.Open => OpenFileForChat(intent.Query),
                FileIntentKind.Read => ReadFileForChat(intent.Query),
                _ => "Astra does not know how to handle that file action yet."
            };
        }

        private static string SearchFilesForChat(string query)
        {
            if (!DataManager.Data.AgentConfig.AllowFileRead)
                return "Trong cài đặt Agent, quyền đọc/tìm file của Astra đang tắt.";

            if (!TryNormalizeSearchQuery(query, out string safeQuery))
                return "Cậu cho tớ ít nhất 3 ký tự bình thường để tìm nhé. Tớ không nhận wildcard ở đây.";

            var matches = FindSafeFiles(safeQuery, 8).ToList();
            if (matches.Count == 0)
                return $"Tớ chưa tìm thấy file nào trong vùng an toàn khớp với: {safeQuery}";

            var lines = matches.Select((path, index) => $"{index + 1}. {Path.GetFileName(path)}\n   {path}");
            return "Tớ tìm thấy mấy file này:\n" + string.Join(Environment.NewLine, lines);
        }

        private static string OpenFileForChat(string queryOrPath)
        {
            if (!DataManager.Data.AgentConfig.AllowFileRead)
                return "Trong cài đặt Agent, quyền mở file của Astra đang tắt.";

            if (!TryResolveSafeFile(queryOrPath, out string? path, out string error))
                return error;

            try
            {
                Process.Start(new ProcessStartInfo(path!) { UseShellExecute = true });
                return $"Tớ mở file này rồi nha: {Path.GetFileName(path)}";
            }
            catch
            {
                return "Tớ tìm thấy file, nhưng Windows không mở được nó.";
            }
        }

        private static string ReadFileForChat(string queryOrPath)
        {
            if (!DataManager.Data.AgentConfig.AllowFileRead)
                return "Trong cài đặt Agent, quyền đọc file của Astra đang tắt.";

            if (!TryResolveSafeFile(queryOrPath, out string? path, out string error))
                return error;

            FileInfo info = new(path!);
            if (!IsReadableTextFile(info))
                return "Hiện tại tớ chỉ đọc được file text/code nhỏ thôi. File này thì cậu thử mở trực tiếp nhé.";

            try
            {
                string text = File.ReadAllText(path!);
                const int maxChars = 8000;
                string excerpt = text.Length > maxChars ? text[..maxChars] + "\n\n[Excerpt trimmed by Astra.]" : text;
                return $"Tớ đọc được {Path.GetFileName(path)}:\n\n{excerpt}";
            }
            catch
            {
                return "Tớ tìm thấy file, nhưng không đọc được nội dung.";
            }
        }

        private static string PrepareAppendFileForChat(string queryOrPath, string content)
        {
            if (!DataManager.Data.AgentConfig.AllowFileWrite)
                return "Trong cài đặt Agent, quyền ghi file của Astra đang tắt.";
            if (string.IsNullOrWhiteSpace(content))
                return "Cậu đưa nội dung cần ghi thêm cho tớ đã nhé.";
            if (!TryResolveSafeFile(queryOrPath, out string? path, out string error))
                return error;
            if (!TryValidateEditableTextFile(path!, out error))
                return error;

            string preview = TrimForDialog(content);
            string prompt =
                $"Tớ tìm thấy file này:\n{path}\n\nTớ có thể ghi thêm đoạn này vào cuối file:\n\n{preview}\n\nNếu đúng ý cậu, nhắn \"okay\" rồi tớ làm.";
            return ConfirmOrExecute(
                $"append text to {Path.GetFileName(path)}",
                prompt,
                () => ExecuteAppendFile(path!, content),
                DataManager.Data.AgentConfig.AskBeforeFileWrite);
        }

        private static string ExecuteAppendFile(string path, string content)
        {
            try
            {
                string backup = "";
                if (DataManager.Data.AgentConfig.CreateFileBackups)
                    backup = DataManager.CreateFileBackup(path, "append");

                File.AppendAllText(path, Environment.NewLine + content);
                DataManager.AddAgentJob("file_append", $"Appended text to {Path.GetFileName(path)}", "completed", path, backup);
                return string.IsNullOrWhiteSpace(backup)
                    ? $"Xong rồi nha, tớ đã ghi thêm vào {Path.GetFileName(path)}."
                    : $"Xong rồi nha, tớ đã ghi thêm vào {Path.GetFileName(path)}.\nBản sao lưu: {backup}";
            }
            catch
            {
                DataManager.AddAgentJob("file_append", $"Append failed for {Path.GetFileName(path)}", "failed", path);
                return "Tớ chưa ghi thêm được vào file đó. Có lẽ file đang bị khóa hoặc tớ không có quyền ghi.";
            }
        }

        private static string PrepareReplaceInFileForChat(string queryOrPath, string find, string replace)
        {
            if (!DataManager.Data.AgentConfig.AllowFileWrite)
                return "Trong cài đặt Agent, quyền ghi file của Astra đang tắt.";
            if (string.IsNullOrEmpty(find))
                return "Cậu đưa chính xác đoạn cần tìm thì tớ mới sửa an toàn được.";
            if (!TryResolveSafeFile(queryOrPath, out string? path, out string error))
                return error;
            if (!TryValidateEditableTextFile(path!, out error))
                return error;

            try
            {
                string text = File.ReadAllText(path!);
                int count = CountOccurrences(text, find);
                if (count == 0)
                    return "Tớ đọc file rồi, nhưng không tìm thấy đúng đoạn đó.";

                string preview = $"Tớ sẽ thay {count} chỗ trong:\n{path}\n\nĐoạn cần tìm:\n{TrimForDialog(find)}\n\nThay bằng:\n{TrimForDialog(replace)}";
                return ConfirmOrExecute(
                    $"replace text in {Path.GetFileName(path)}",
                    $"{preview}\n\nNếu đúng ý cậu, nhắn \"okay\" rồi tớ sửa.",
                    () => ExecuteReplaceInFile(path!, find, replace),
                    DataManager.Data.AgentConfig.AskBeforeFileWrite);
            }
            catch
            {
                return "Tớ chưa chuẩn bị được chỉnh sửa file này.";
            }
        }

        private static string ExecuteReplaceInFile(string path, string find, string replace)
        {
            try
            {
                string text = File.ReadAllText(path);
                int count = CountOccurrences(text, find);
                if (count == 0)
                    return "Tớ kiểm tra lại rồi, đoạn đó không còn trong file nữa.";

                string backup = "";
                if (DataManager.Data.AgentConfig.CreateFileBackups)
                    backup = DataManager.CreateFileBackup(path, "replace");

                File.WriteAllText(path, text.Replace(find, replace));
                DataManager.AddAgentJob("file_replace", $"Replaced {count} occurrence(s) in {Path.GetFileName(path)}", "completed", path, backup);
                return string.IsNullOrWhiteSpace(backup)
                    ? $"Xong rồi, tớ đã sửa {count} chỗ trong {Path.GetFileName(path)}."
                    : $"Xong rồi, tớ đã sửa {count} chỗ trong {Path.GetFileName(path)}.\nBản sao lưu: {backup}";
            }
            catch
            {
                DataManager.AddAgentJob("file_replace", $"Replace failed for {Path.GetFileName(path)}", "failed", path);
                return "Tớ chưa sửa được file đó. Có thể file đang bị khóa hoặc quyền ghi không đủ.";
            }
        }

        private static string PrepareCreateTextFileForChat(string targetPath, string content)
        {
            if (!DataManager.Data.AgentConfig.AllowFileWrite)
                return "Trong cài đặt Agent, quyền ghi file của Astra đang tắt.";
            if (!TryResolveSafeTargetPath(targetPath, out string? path, out string error))
                return error;
            if (File.Exists(path))
                return "File đó đã tồn tại rồi. Tớ sẽ không ghi đè từ chat đâu.";
            if (!IsReadableTextFile(new FileInfo(path!)))
                return "Hiện tại tớ chỉ tạo file text/code an toàn thôi.";

            string preview = $"Tớ sẽ tạo file:\n{path}\n\nNội dung:\n{TrimForDialog(content)}";
            return ConfirmOrExecute(
                $"create {Path.GetFileName(path)}",
                $"{preview}\n\nNếu đúng ý cậu, nhắn \"okay\" rồi tớ tạo.",
                () => ExecuteCreateTextFile(path!, content),
                DataManager.Data.AgentConfig.AskBeforeFileWrite);
        }

        private static string ExecuteCreateTextFile(string path, string content)
        {
            try
            {
                if (File.Exists(path))
                    return "File đó đã tồn tại rồi, nên tớ không ghi đè.";

                File.WriteAllText(path, content ?? "");
                DataManager.AddAgentJob("file_create", $"Created {Path.GetFileName(path)}", "completed", path);
                return $"Xong rồi nha, tớ đã tạo file {Path.GetFileName(path)}.";
            }
            catch
            {
                DataManager.AddAgentJob("file_create", $"Create failed for {Path.GetFileName(path)}", "failed", path);
                return "Tớ chưa tạo được file đó. Cậu kiểm tra lại thư mục đích giúp tớ nhé.";
            }
        }

        private static string PrepareRunCommandForChat(string command, string? workingDirectory)
        {
            if (!DataManager.Data.AgentConfig.AllowCommandRun)
                return "Trong cài đặt Agent, quyền chạy lệnh của Astra đang tắt.";

            command = command.Trim();
            if (command.Length == 0)
                return "Cậu đưa lệnh cần chạy cho tớ đã nhé.";
            if (command.Length > 1000)
                return "Lệnh này dài quá mức an toàn cho Agent mode.";
            if (IsBlockedCommand(command))
            {
                DataManager.AddAgentJob("command", "Blocked destructive-looking command", "blocked", workingDirectory ?? "", command);
                return "Tớ chặn lệnh đó rồi. Nó trông có khả năng phá dữ liệu hoặc can thiệp hệ thống.";
            }
            if (!IsAllowedCommand(command))
            {
                DataManager.AddAgentJob("command", "Blocked command outside allowlist", "blocked", workingDirectory ?? "", command);
                return "Tớ chỉ chạy lệnh kiểm tra/build/test không phá dữ liệu từ chat thôi. Cậu có thể dùng project build, project inspect, tìm/đọc file, git status, dotnet build/test, rg, dir hoặc ls.";
            }
            if (!TryResolveSafeDirectory(workingDirectory, out string cwd, out string error))
                return error;

            string prompt = $"Thư mục chạy:\n{cwd}\n\nLệnh:\n{command}";
            return ConfirmOrExecute(
                "run local command",
                $"{prompt}\n\nNếu đúng ý cậu, nhắn \"okay\" rồi tớ chạy.",
                () => ExecuteRunCommand(command, cwd),
                DataManager.Data.AgentConfig.AskBeforeCommands);
        }

        private static string ExecuteRunCommand(string command, string cwd)
        {
            try
            {
                using var process = new Process();
                process.StartInfo = new ProcessStartInfo("powershell.exe")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    WorkingDirectory = cwd
                };
                process.StartInfo.ArgumentList.Add("-NoProfile");
                process.StartInfo.ArgumentList.Add("-NonInteractive");
                process.StartInfo.ArgumentList.Add("-Command");
                process.StartInfo.ArgumentList.Add(command);

                process.Start();
                var outputTask = process.StandardOutput.ReadToEndAsync();
                var errorTask = process.StandardError.ReadToEndAsync();
                bool exited = process.WaitForExit(15_000);

                if (!exited)
                {
                    try { process.Kill(entireProcessTree: true); } catch { }
                    DataManager.AddAgentJob("command", "Command timed out", "failed", cwd, command);
                    return "Lệnh chạy quá 15 giây nên tớ đã dừng lại.";
                }

                string output = outputTask.GetAwaiter().GetResult();
                string stderr = errorTask.GetAwaiter().GetResult();
                string combined = (output + (string.IsNullOrWhiteSpace(stderr) ? "" : "\nErrors:\n" + stderr)).Trim();
                if (string.IsNullOrWhiteSpace(combined))
                    combined = $"Lệnh kết thúc với exit code {process.ExitCode}.";

                DataManager.AddAgentJob("command", $"Command exit code {process.ExitCode}", process.ExitCode == 0 ? "completed" : "failed", cwd, command);
                return $"Kết quả lệnh:\n{TrimForChat(combined, 6000)}";
            }
            catch
            {
                DataManager.AddAgentJob("command", "Command failed to start", "failed", cwd, command);
                return "Tớ chưa chạy được lệnh đó.";
            }
        }

        private static string InspectProjectForChat(string queryOrPath)
        {
            if (!DataManager.Data.AgentConfig.AllowFileRead)
                return "Tớ chưa thể xem project vì quyền đọc file đang tắt trong cài đặt Agent.";

            if (!TryResolveSafeProjectDirectory(queryOrPath, out string projectDir, out string error))
                return error;

            try
            {
                var options = new EnumerationOptions
                {
                    IgnoreInaccessible = true,
                    RecurseSubdirectories = true,
                    AttributesToSkip = FileAttributes.System
                };

                var allFiles = Directory.EnumerateFiles(projectDir, "*", options)
                    .Where(path => !IsInsideIgnoredProjectFolder(path))
                    .Take(5000)
                    .ToList();

                var csproj = allFiles.Where(path => path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)).ToList();
                var sln = allFiles.Where(path => path.EndsWith(".sln", StringComparison.OrdinalIgnoreCase)).ToList();
                var codeFiles = allFiles.Where(path => IsSafeTextExtension(Path.GetExtension(path))).ToList();
                var topExtensions = allFiles
                    .Select(path => Path.GetExtension(path).ToLowerInvariant())
                    .Where(ext => !string.IsNullOrWhiteSpace(ext))
                    .GroupBy(ext => ext)
                    .OrderByDescending(group => group.Count())
                    .Take(8)
                    .Select(group => $"{group.Key}: {group.Count()}");

                var sampleFiles = codeFiles
                    .Take(18)
                    .Select(path => Path.GetRelativePath(projectDir, path));

                return
                    $"Project: {projectDir}\n" +
                    $"Files scanned: {allFiles.Count}\n" +
                    $"Solutions: {sln.Count}, C# projects: {csproj.Count}, text/code files: {codeFiles.Count}\n" +
                    $"Top extensions: {string.Join(", ", topExtensions)}\n\n" +
                    $"Notable files:\n{string.Join(Environment.NewLine, sampleFiles)}";
            }
            catch
            {
                return "Tớ chưa xem được thư mục project đó.";
            }
        }

        private static string PrepareBuildDotnetProjectForChat(string queryOrPath)
        {
            if (!DataManager.Data.AgentConfig.AllowCommandRun)
                return "Tớ chưa thể build project vì quyền chạy lệnh đang tắt trong cài đặt Agent.";

            if (!TryResolveDotnetProject(queryOrPath, out string projectPath, out string error))
                return error;

            string outputPath = Path.Combine(Path.GetDirectoryName(projectPath)!, "bin", "astra-agent-check");
            string command = $"dotnet build \"{projectPath}\" -o \"{outputPath}\"";
            return ConfirmOrExecute(
                $"build {Path.GetFileName(projectPath)}",
                $"I can build this project:\n{projectPath}\n\nOutput:\n{outputPath}\n\nSay \"okay\" and I will run the build.",
                () => ExecuteRunCommand(command, Path.GetDirectoryName(projectPath)!),
                DataManager.Data.AgentConfig.AskBeforeProjectBuild);
        }

        private static string BuildTodayScheduleSummary()
        {
            DateTime today = DateTime.Today;
            string dateKey = today.ToString("yyyy-MM-dd");
            var parts = new List<string>();

            if (DataManager.Data.Tasks.TryGetValue(dateKey, out string? taskText) && !string.IsNullOrWhiteSpace(taskText))
            {
                string tasks = string.Join("; ", taskText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()));
                parts.Add($"Tasks: {tasks}");
            }

            var events = DataManager.Data.Events.Where(e => IsEventOnDate(e, today)).Select(e => e.Title).Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
            if (events.Count > 0)
                parts.Add($"Events: {string.Join(", ", events)}");

            return parts.Count == 0
                ? "Today is clear in Astra Calendar."
                : $"Here is today in Astra Calendar. {string.Join(" ", parts)}";
        }

        private static IEnumerable<string> FindSafeFiles(string query, int limit)
        {
            var options = new EnumerationOptions
            {
                IgnoreInaccessible = true,
                RecurseSubdirectories = true,
                AttributesToSkip = FileAttributes.System
            };

            foreach (string root in GetSafeFileRoots().Where(Directory.Exists))
            {
                IEnumerable<string> files;
                try
                {
                    files = Directory.EnumerateFiles(root, "*", options)
                        .Where(path => Path.GetFileName(path).Contains(query, StringComparison.OrdinalIgnoreCase))
                        .Take(limit);
                }
                catch
                {
                    continue;
                }

                foreach (string file in files)
                {
                    yield return file;
                    if (--limit <= 0)
                        yield break;
                }
            }
        }

        private static bool TryResolveSafeFile(string queryOrPath, out string? path, out string error)
        {
            path = null;
            error = "";
            string candidate = ExpandUserPath(queryOrPath.Trim().Trim('"'));

            if (string.IsNullOrWhiteSpace(candidate))
            {
                error = "Cậu cho tớ biết cần dùng file nào nhé.";
                return false;
            }

            try
            {
                if (Path.IsPathFullyQualified(candidate))
                {
                    string fullPath = Path.GetFullPath(candidate);
                    if (!File.Exists(fullPath) && !Directory.Exists(fullPath))
                    {
                        error = "File hoặc thư mục đó không tồn tại.";
                        return false;
                    }

                    if (!IsInsideSafeFileRoot(fullPath))
                    {
                        error = "Hiện tại tớ chỉ làm việc trong vùng an toàn: Desktop, Documents, Downloads và source.";
                        return false;
                    }

                    path = fullPath;
                    return true;
                }
            }
            catch
            {
                error = "Đường dẫn đó có vẻ không hợp lệ.";
                return false;
            }

            if (!TryNormalizeSearchQuery(candidate, out string safeQuery))
            {
                error = "Cậu cho tớ ít nhất 3 ký tự bình thường để tìm nhé. Tớ không nhận wildcard ở đây.";
                return false;
            }

            path = FindSafeFiles(safeQuery, 1).FirstOrDefault();
            if (path == null)
            {
                error = $"Tớ chưa tìm thấy file nào trong vùng an toàn khớp với: {safeQuery}";
                return false;
            }

            return true;
        }

        private static bool TryResolveSafeTargetPath(string targetPath, out string? path, out string error)
        {
            path = null;
            error = "";
            string candidate = ExpandUserPath(targetPath.Trim().Trim('"'));

            if (string.IsNullOrWhiteSpace(candidate) || !Path.IsPathFullyQualified(candidate))
            {
                error = "Creating a file requires a full path inside a safe folder.";
                return false;
            }

            try
            {
                string fullPath = Path.GetFullPath(candidate);
                string? parent = Path.GetDirectoryName(fullPath);
                if (string.IsNullOrWhiteSpace(parent) || !Directory.Exists(parent))
                {
                    error = "The destination folder does not exist.";
                    return false;
                }

                if (!IsInsideSafeFileRoot(fullPath))
                {
                    error = "Astra can only create files inside safe user folders: Desktop, Documents, Downloads, and source.";
                    return false;
                }

                path = fullPath;
                return true;
            }
            catch
            {
                error = "That file path does not look valid.";
                return false;
            }
        }

        private static bool TryValidateEditableTextFile(string path, out string error)
        {
            error = "";
            var info = new FileInfo(path);
            if (!IsReadableTextFile(info))
            {
                error = "Astra can only edit small text/code files for now.";
                return false;
            }

            return true;
        }

        private static bool TryResolveSafeDirectory(string? workingDirectory, out string directory, out string error)
        {
            error = "";
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string fallback = Directory.Exists(Path.Combine(userProfile, "source"))
                ? Path.Combine(userProfile, "source")
                : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

            directory = string.IsNullOrWhiteSpace(workingDirectory) ? fallback : ExpandUserPath(workingDirectory.Trim().Trim('"'));

            try
            {
                directory = Path.GetFullPath(directory);
                if (!Directory.Exists(directory))
                {
                    error = "That working directory does not exist.";
                    return false;
                }

                if (!IsInsideSafeFileRoot(directory))
                {
                    error = "Astra can only run commands inside safe user folders: Desktop, Documents, Downloads, and source.";
                    return false;
                }

                return true;
            }
            catch
            {
                error = "That working directory does not look valid.";
                return false;
            }
        }

        private static bool TryResolveSafeProjectDirectory(string queryOrPath, out string directory, out string error)
        {
            directory = "";
            error = "";
            string candidate = ExpandUserPath((queryOrPath ?? "").Trim().Trim('"'));

            if (!string.IsNullOrWhiteSpace(candidate) && Path.IsPathFullyQualified(candidate))
            {
                try
                {
                    string fullPath = Path.GetFullPath(candidate);
                    directory = File.Exists(fullPath) ? Path.GetDirectoryName(fullPath)! : fullPath;
                    if (!Directory.Exists(directory))
                    {
                        error = "That project folder does not exist.";
                        return false;
                    }

                    if (!IsInsideSafeFileRoot(directory))
                    {
                        error = "Astra can only inspect projects inside safe user folders.";
                        return false;
                    }

                    return true;
                }
                catch
                {
                    error = "That project path does not look valid.";
                    return false;
                }
            }

            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string sourceRoot = Path.Combine(userProfile, "source");
            if (string.IsNullOrWhiteSpace(candidate))
            {
                directory = Directory.Exists(sourceRoot) ? sourceRoot : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                return true;
            }

            if (!TryNormalizeSearchQuery(candidate, out string safeQuery))
            {
                error = "Cậu cho tớ tên thư mục project hoặc đường dẫn đầy đủ trong vùng an toàn nhé.";
                return false;
            }

            foreach (string root in GetSafeFileRoots().Where(Directory.Exists))
            {
                try
                {
                    string? match = Directory.EnumerateDirectories(root, "*", new EnumerationOptions
                    {
                        IgnoreInaccessible = true,
                        RecurseSubdirectories = true,
                        AttributesToSkip = FileAttributes.System
                    }).FirstOrDefault(path => Path.GetFileName(path).Contains(safeQuery, StringComparison.OrdinalIgnoreCase));

                    if (match != null)
                    {
                        directory = match;
                        return true;
                    }
                }
                catch { }
            }

            error = $"Astra could not find a safe project folder matching: {safeQuery}";
            return false;
        }

        private static bool TryResolveDotnetProject(string queryOrPath, out string projectPath, out string error)
        {
            projectPath = "";
            if (!TryResolveSafeProjectDirectory(queryOrPath, out string projectDir, out error))
                return false;

            try
            {
                if (File.Exists(projectDir) && projectDir.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
                {
                    projectPath = projectDir;
                    return true;
                }

                var options = new EnumerationOptions
                {
                    IgnoreInaccessible = true,
                    RecurseSubdirectories = true,
                    AttributesToSkip = FileAttributes.System
                };

                string? found = Directory.EnumerateFiles(projectDir, "*.csproj", options)
                    .Where(path => !IsInsideIgnoredProjectFolder(path))
                    .OrderBy(path => path.Length)
                    .FirstOrDefault();

                if (found == null)
                {
                    error = "Astra could not find a .csproj file in that project.";
                    return false;
                }

                projectPath = found;
                return true;
            }
            catch
            {
                error = "Astra could not search that project for a .csproj file.";
                return false;
            }
        }

        private static bool IsInsideIgnoredProjectFolder(string path)
        {
            string normalized = path.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
            string separator = Path.DirectorySeparatorChar.ToString();
            string[] ignored =
            {
                separator + "bin" + separator,
                separator + "obj" + separator,
                separator + ".git" + separator,
                separator + ".vs" + separator,
                separator + "node_modules" + separator,
                separator + "packages" + separator
            };

            return ignored.Any(part => normalized.Contains(part, StringComparison.OrdinalIgnoreCase));
        }

        private static string[] GetSafeFileRoots()
        {
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                Path.Combine(userProfile, "Downloads"),
                Path.Combine(userProfile, "source")
            };
        }

        private static string ExpandUserPath(string path)
        {
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (path.Equals("~", StringComparison.Ordinal))
                return userProfile;
            if (path.StartsWith("~/", StringComparison.Ordinal) || path.StartsWith("~\\", StringComparison.Ordinal))
                return Path.Combine(userProfile, path[2..]);
            if (path.StartsWith("%USERPROFILE%", StringComparison.OrdinalIgnoreCase))
                return userProfile + path["%USERPROFILE%".Length..];

            string normalized = path.Replace('/', Path.DirectorySeparatorChar);
            string[] knownUserFolders = { "Downloads", "Desktop", "Documents", "source" };
            foreach (string folder in knownUserFolders)
            {
                if (normalized.Equals(folder, StringComparison.OrdinalIgnoreCase))
                    return Path.Combine(userProfile, folder);
                string prefix = folder + Path.DirectorySeparatorChar;
                if (normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return Path.Combine(userProfile, folder, normalized[prefix.Length..]);
            }

            return path;
        }

        private static bool IsInsideSafeFileRoot(string path)
        {
            string fullPath = Path.GetFullPath(path);
            foreach (string root in GetSafeFileRoots().Where(Directory.Exists))
            {
                string rootPath = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string fullRoot = EnsureTrailingSeparator(rootPath);
                if (fullPath.Equals(rootPath, StringComparison.OrdinalIgnoreCase) ||
                    fullPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static bool TryNormalizeSearchQuery(string query, out string normalizedQuery)
        {
            normalizedQuery = query.Trim();
            if (normalizedQuery.Length < 3 || normalizedQuery.Length > 120) return false;
            if (normalizedQuery.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return false;
            if (normalizedQuery.Contains('*') || normalizedQuery.Contains('?')) return false;
            return true;
        }

        private static bool IsReadableTextFile(FileInfo info)
        {
            if (info.Exists && info.Length > 512_000)
                return false;

            return IsSafeTextExtension(info.Extension);
        }

        private static bool IsSafeTextExtension(string extension)
        {
            extension = extension.ToLowerInvariant();
            string[] readable =
            {
                ".txt", ".md", ".json", ".xml", ".xaml", ".cs", ".csproj", ".sln",
                ".config", ".csv", ".tsv", ".html", ".css", ".js", ".ts", ".tsx",
                ".jsx", ".py", ".ps1", ".bat", ".cmd", ".yml", ".yaml", ".ini",
                ".log", ".sql"
            };

            return readable.Contains(extension);
        }

        private static string ExtractFileQuery(string input)
        {
            string query = Regex.Replace(input, @"(?i)\b(please\s+)?(find|search|open|read|show)\s+(the\s+)?(file|folder|document)?\b", "");
            query = Regex.Replace(query, @"(?i)\b(tim|kiem|mo|doc)\s+(file|folder|thu muc|tai lieu)?\b", "");
            query = query.Replace("called", "", StringComparison.OrdinalIgnoreCase)
                         .Replace("named", "", StringComparison.OrdinalIgnoreCase);
            return CleanTitle(query, "");
        }

        private static string ExtractBrowserQuery(string input)
        {
            string query = "";
            string[] patterns =
            {
                @"(?i)\b(?:then\s+)?(?:search|google|look\s+up|web\s+search|search\s+web)\s+(?:for\s+)?(?<query>.+)$",
                @"(?i)\b(?:tìm\s+kiếm|tim\s+kiem|tìm|tim)\s+(?<query>.+)$"
            };

            foreach (string pattern in patterns)
            {
                Match match = Regex.Match(input, pattern);
                if (match.Success)
                {
                    query = match.Groups["query"].Value;
                    break;
                }
            }

            query = Regex.Replace(query, @"(?i)\b(?:in|on|with|bằng|bang|trên|tren)\s+(?:microsoft\s+edge|edge|browser|trình duyệt|trinh duyet)\b", "");
            query = Regex.Replace(query, @"(?i)\b(?:for me|giùm tớ|gium to|giúp tớ|giup to|cho tớ|cho to)\b", "");
            return CleanTitle(query, "");
        }

        private static string ExtractProjectQuery(string input)
        {
            string query = Regex.Replace(input, @"(?i)\b(please\s+)?(inspect|summarize|scan|build|compile)\s+(the\s+)?(project|repo|repository)?\b", "");
            query = Regex.Replace(query, @"(?i)\b(dotnet build|xem|doc|build)\s+(project|repo|repository)?\b", "");
            query = query.Replace("called", "", StringComparison.OrdinalIgnoreCase)
                         .Replace("named", "", StringComparison.OrdinalIgnoreCase);
            return CleanTitle(query, "");
        }

        private static string ExtractThreadQuery(string input)
        {
            string query = Regex.Replace(input, @"(?i)\b(please\s+)?(new|start|list|show|switch|open|search|find)\s+(a\s+)?(chat|thread|chat thread|conversation|convo)?\b", "");
            query = Regex.Replace(query, @"(?i)\b(tao|mo|chuyen|tim|danh sach)\s+(chat|thread|cuoc tro chuyen)?\b", "");
            query = query.Replace("called", "", StringComparison.OrdinalIgnoreCase)
                         .Replace("named", "", StringComparison.OrdinalIgnoreCase)
                         .Replace("for", "", StringComparison.OrdinalIgnoreCase);
            return CleanTitle(query, "Astra Chat");
        }

        private static string ExtractUserQuery(string input)
        {
            string query = Regex.Replace(input, @"(?i)\b(please\s+)?(create|new|switch|list|show)\s+(a\s+)?(user|profile|local user|local profile)?\b", "");
            query = Regex.Replace(query, @"(?i)\b(tao|chuyen|doi|danh sach)\s+(user|profile)?\b", "");
            query = query.Replace("called", "", StringComparison.OrdinalIgnoreCase)
                         .Replace("named", "", StringComparison.OrdinalIgnoreCase)
                         .Replace("to", "", StringComparison.OrdinalIgnoreCase);
            return CleanTitle(query, "User");
        }

        private static bool IsEventOnDate(AstraEvent ev, DateTime date)
        {
            if (ev.Date.Date == date.Date) return true;
            if (ev.Date.Date > date.Date) return false;

            return ev.Repeat switch
            {
                "Hàng tuần" => ev.Date.DayOfWeek == date.DayOfWeek,
                "Hàng tháng" => ev.Date.Day == date.Day,
                "Hàng năm" => ev.Date.Day == date.Day && ev.Date.Month == date.Month,
                _ => false
            };
        }

        private static bool TryParseRelativeMinutes(string normalized, out int minutes)
        {
            minutes = 0;
            string[] patterns =
            {
                @"(?:in|after|for|trong|sau)\s+(\d{1,3})\s*(?:m|min|mins|minute|minutes|p|phut)\b",
                @"\b(\d{1,3})\s*(?:m|min|mins|minute|minutes|p|phut)\s*(?:from now|later|nua)?\b"
            };

            foreach (string pattern in patterns)
            {
                Match match = Regex.Match(normalized, pattern, RegexOptions.IgnoreCase);
                if (match.Success && int.TryParse(match.Groups[1].Value, out minutes))
                {
                    minutes = Math.Clamp(minutes, 1, 240);
                    return true;
                }
            }

            return false;
        }

        private static bool TryParseAbsoluteTime(string normalized, out DateTime dueAt)
        {
            dueAt = DateTime.MinValue;
            Match match = Regex.Match(normalized, @"(?:at|luc|vao)\s+(\d{1,2})(?:[:h](\d{2}))?\s*(am|pm)?\b", RegexOptions.IgnoreCase);
            if (!match.Success)
                match = Regex.Match(normalized, @"\b(\d{1,2})(?::(\d{2}))\s*(am|pm)?\b", RegexOptions.IgnoreCase);
            if (!match.Success)
                match = Regex.Match(normalized, @"\b(\d{1,2})\s*(am|pm)\b", RegexOptions.IgnoreCase);
            if (!match.Success || !int.TryParse(match.Groups[1].Value, out int hour))
                return false;

            int minute = 0;
            if (match.Groups.Count > 2 && match.Groups[2].Success)
                _ = int.TryParse(match.Groups[2].Value, out minute);

            string amPm = match.Groups.Count > 3 ? match.Groups[3].Value.ToLowerInvariant() : "";
            if (amPm == "pm" && hour < 12) hour += 12;
            if (amPm == "am" && hour == 12) hour = 0;
            if (hour is < 0 or > 23 || minute is < 0 or > 59)
                return false;

            DateTime date = normalized.Contains("tomorrow") || normalized.Contains("ngay mai")
                ? DateTime.Today.AddDays(1)
                : DateTime.Today;
            dueAt = date.AddHours(hour).AddMinutes(minute);
            if (dueAt <= DateTime.Now && date == DateTime.Today)
                dueAt = dueAt.AddDays(1);

            return true;
        }

        private static string ExtractReminderTitle(string input)
        {
            string title = input;
            title = Regex.Replace(title, @"(?i)\b(please\s+)?(remind me to|remind me|set a reminder to|set a reminder|notify me to|notify me)\b", "");
            title = Regex.Replace(title, @"(?i)\b(nhắc|nhac)\s*(tôi|toi|tớ|to|mình|minh|tui|em|anh)?\s*(là|la|rằng|rang)?\s*", "");
            title = Regex.Replace(title, @"(?i)\b(in|after|for)\s+\d{1,3}\s*(m|min|mins|minute|minutes)\b.*$", "");
            title = Regex.Replace(title, @"(?i)\b(trong|sau)\s+\d{1,3}\s*(p|phut|phút)\b.*$", "");
            title = Regex.Replace(title, @"(?i)\b\d{1,3}\s*(m|min|mins|minute|minutes|p|phut|phút)\s*(later|from now|nữa|nua)?\b", "");
            title = Regex.Replace(title, @"(?i)\b(at|lúc|luc|vào|vao)\s+\d{1,2}([:hH]\d{2})?\s*(am|pm)?\b", "");
            return CleanTitle(title, "Reminder");
        }

        private static string ExtractTimerTitle(string input)
        {
            string normalized = NormalizeForIntent(input);
            if (normalized.Contains("pomodoro"))
                return "Pomodoro focus session";
            if (normalized.Contains("focus") || normalized.Contains("tap trung"))
                return "Focus session";
            return "Timer";
        }

        private static bool TryResolveActionDateTime(ToolAction action, out DateTime value)
        {
            value = DateTime.Today;
            if (!DateTime.TryParseExact(action.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date))
                date = DateTime.Today;

            value = date;
            if (!string.IsNullOrWhiteSpace(action.Time) &&
                TimeSpan.TryParseExact(action.Time, @"hh\:mm", CultureInfo.InvariantCulture, out TimeSpan time))
            {
                value = date.Date.Add(time);
            }

            return true;
        }

        private static bool IsBlockedCommand(string command)
        {
            string normalized = NormalizeForIntent(command);
            string padded = " " + normalized + " ";
            string[] blocked =
            {
                " remove-item ", " rm ", " del ", " erase ", " rmdir ", " rd ",
                " format ", " diskpart ", " shutdown ", " restart-computer ",
                " stop-computer ", " taskkill ", " git reset ", " git clean ",
                " set-executionpolicy ", " reg delete ", " cipher ", " takeown ",
                " icacls ", " invoke-expression ", " iex ", " start-process ",
                " new-object ", " add-type ", " invoke-webrequest ", " iwr ",
                " curl ", " wget ", " certutil ", " bitsadmin ", " sc.exe "
            };

            string[] blockedSyntax = { "&&", "||", "|", ";", "`", "$(", ">", "<" };
            return blocked.Any(padded.Contains) || blockedSyntax.Any(command.Contains);
        }

        private static bool IsAllowedCommand(string command)
        {
            string normalized = NormalizeForIntent(command).Trim();
            string[] allowedPrefixes =
            {
                "dotnet build", "dotnet test", "dotnet restore", "dotnet --info",
                "git status", "git diff", "git log", "git show",
                "dir", "ls", "get-childitem", "pwd", "get-location",
                "rg ", "where.exe ", "echo "
            };

            return allowedPrefixes.Any(prefix =>
            {
                string trimmed = prefix.Trim();
                return normalized.Equals(trimmed, StringComparison.OrdinalIgnoreCase) ||
                       normalized.StartsWith(trimmed + " ", StringComparison.OrdinalIgnoreCase);
            });
        }

        private static int CountOccurrences(string text, string find)
        {
            int count = 0;
            int index = 0;
            while ((index = text.IndexOf(find, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += find.Length;
            }

            return count;
        }

        private static string TrimForDialog(string value) => TrimForChat(value, 1200);

        private static string TrimForChat(string value, int maxChars)
        {
            if (value.Length <= maxChars)
                return value;

            return value[..maxChars] + "\n\n[Trimmed by Astra.]";
        }

        private static void AddTaskLine(DateTime date, string line)
        {
            string dateKey = date.ToString("yyyy-MM-dd");
            string cleanLine = CleanTitle(line, "Task");
            if (DataManager.Data.Tasks.TryGetValue(dateKey, out string? existing) && !string.IsNullOrWhiteSpace(existing))
                DataManager.Data.Tasks[dateKey] = existing.TrimEnd() + Environment.NewLine + cleanLine;
            else
                DataManager.Data.Tasks[dateKey] = cleanLine;
        }

        private static void RecordLocalChat(string userText, string reply)
        {
            DataManager.AddChatMessage("user", userText, "local_agent", save: false);
            DataManager.AddChatMessage("assistant", reply, "local_agent", save: true);
        }

        private static bool TryExtractToolEnvelope(string rawReply, out ToolEnvelope? envelope)
        {
            envelope = null;
            string trimmed = rawReply.Trim();
            int start = trimmed.IndexOf('{');
            int end = trimmed.LastIndexOf('}');
            if (start < 0 || end <= start)
                return false;

            string json = trimmed[start..(end + 1)];
            try
            {
                envelope = JsonSerializer.Deserialize<ToolEnvelope>(json, ToolJsonOptions);
                return envelope?.Actions != null && envelope.Actions.Count > 0;
            }
            catch
            {
                envelope = null;
                return false;
            }
        }

        private static string CleanTitle(string? value, string fallback)
        {
            string title = Regex.Replace(value ?? "", @"\s+", " ").Trim(' ', '.', ',', ':', ';', '-', '!');
            return string.IsNullOrWhiteSpace(title) ? fallback : title;
        }

        private static bool ContainsAny(string value, params string[] needles) => needles.Any(value.Contains);

        private static string NormalizeForIntent(string input)
        {
            string lower = input.ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var builder = new StringBuilder(lower.Length);
            foreach (char c in lower)
            {
                UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(c);
                if (category != UnicodeCategory.NonSpacingMark)
                    builder.Append(c);
            }

            return builder.ToString().Normalize(NormalizationForm.FormC);
        }

        private static string EnsureTrailingSeparator(string path)
        {
            return path.EndsWith(Path.DirectorySeparatorChar) ? path : path + Path.DirectorySeparatorChar;
        }

        private sealed record CreateFileIntent(string Path, string Content);

        private sealed record AppendFileIntent(string PathOrQuery, string Content);

        private sealed record ReplaceFileIntent(string PathOrQuery, string Find, string Replace);

        private sealed record FileIntent(FileIntentKind Kind, string Query);

        private sealed record ProjectIntent(ProjectIntentKind Kind, string Query);

        private sealed record ThreadIntent(ThreadIntentKind Kind, string Query);

        private sealed record UserIntent(UserIntentKind Kind, string Query);

        private sealed record BrowserIntent(BrowserIntentKind Kind, string Query);

        private enum FileIntentKind
        {
            Search,
            Open,
            Read
        }

        private enum ProjectIntentKind
        {
            Inspect,
            BuildDotnet
        }

        private enum ThreadIntentKind
        {
            New,
            List,
            Switch,
            Search
        }

        private enum UserIntentKind
        {
            List,
            Create,
            Switch
        }

        private enum BrowserIntentKind
        {
            OpenEdge,
            SearchWeb
        }

        private sealed class TimedIntent
        {
            public TimedIntentKind Kind { get; init; }
            public DateTime DueAt { get; init; }
            public int? DurationMinutes { get; init; }
            public string Title { get; init; } = "";
        }

        private enum TimedIntentKind
        {
            Reminder,
            Timer
        }

        private sealed class ToolEnvelope
        {
            [JsonPropertyName("astra_reply")]
            public string? AstraReply { get; set; }

            [JsonPropertyName("actions")]
            public List<ToolAction> Actions { get; set; } = new();
        }

        private sealed class ToolAction
        {
            [JsonPropertyName("tool")]
            public string? Tool { get; set; }

            [JsonPropertyName("title")]
            public string? Title { get; set; }

            [JsonPropertyName("path")]
            public string? Path { get; set; }

            [JsonPropertyName("query")]
            public string? Query { get; set; }

            [JsonPropertyName("thread_id")]
            public string? ThreadId { get; set; }

            [JsonPropertyName("user_id")]
            public string? UserId { get; set; }

            [JsonPropertyName("user_name")]
            public string? UserName { get; set; }

            [JsonPropertyName("content")]
            public string? Content { get; set; }

            [JsonPropertyName("find")]
            public string? Find { get; set; }

            [JsonPropertyName("replace")]
            public string? Replace { get; set; }

            [JsonPropertyName("command")]
            public string? Command { get; set; }

            [JsonPropertyName("working_directory")]
            public string? WorkingDirectory { get; set; }

            [JsonPropertyName("date")]
            public string? Date { get; set; }

            [JsonPropertyName("time")]
            public string? Time { get; set; }

            [JsonPropertyName("minutes")]
            public int? Minutes { get; set; }

            [JsonPropertyName("days")]
            public int? Days { get; set; }

            [JsonPropertyName("type")]
            public string? Type { get; set; }

            [JsonPropertyName("location")]
            public string? Location { get; set; }

            [JsonPropertyName("repeat")]
            public string? Repeat { get; set; }
        }

        private sealed class PendingAgentAction
        {
            public PendingAgentAction(string description, string prompt, Func<string> execute)
            {
                Description = description;
                Prompt = prompt;
                Execute = execute;
            }

            public string Description { get; }
            public string Prompt { get; }
            public Func<string> Execute { get; }
        }
    }
}
