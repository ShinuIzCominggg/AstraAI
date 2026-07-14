using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;

namespace AstraCosmeris_
{
    public sealed class AstraLanguageFile
    {
        public string Code { get; set; } = "en";
        public string Name { get; set; } = "English";
        public Dictionary<string, string> Strings { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> Literals { get; set; } = new(StringComparer.Ordinal);
        public Dictionary<string, Dictionary<string, string>> Personas { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class AstraLanguageOption
    {
        public string Code { get; init; } = "en";
        public string Name { get; init; } = "English";
        public string FilePath { get; init; } = "";
        public string DisplayName => $"{Name} ({Code})";

        public override string ToString() => DisplayName;
    }

    public static class LanguageManager
    {
        private static readonly Regex SafeLanguageCode = new("^[A-Za-z0-9_-]{2,24}$", RegexOptions.Compiled);
        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
        private static readonly Dictionary<string, AstraLanguageFile> Cache = new(StringComparer.OrdinalIgnoreCase);
        private static readonly object LanguageFilesLock = new();
        private static bool automaticLocalizationInstalled;
        private static bool languageFilesEnsured;

        public static string LanguagesDirectory => Path.Combine(DataManager.AppDataDirectory, "languages");
        public static CultureInfo CurrentCulture => NormalizeLanguageCode(DataManager.Data.UiConfig.LanguageCode) == "vi"
            ? CultureInfo.GetCultureInfo("vi-VN")
            : CultureInfo.GetCultureInfo("en-US");

        public static void EnsureLanguageFiles()
        {
            lock (LanguageFilesLock)
            {
                if (languageFilesEnsured)
                    return;

                Directory.CreateDirectory(LanguagesDirectory);
                SeedLanguageFile(CreateEnglishDefaults());
                SeedLanguageFile(CreateVietnameseDefaults());
                languageFilesEnsured = true;
            }
        }

        public static void Reload()
        {
            lock (LanguageFilesLock)
            {
                Cache.Clear();
                languageFilesEnsured = false;
            }
            EnsureLanguageFiles();
        }

        public static void InstallAutomaticLocalization()
        {
            if (automaticLocalizationInstalled)
                return;

            automaticLocalizationInstalled = true;
            EventManager.RegisterClassHandler(
                typeof(Window),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler(OnLocalizedViewLoaded),
                true);
            EventManager.RegisterClassHandler(
                typeof(System.Windows.Controls.UserControl),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler(OnLocalizedViewLoaded),
                true);
        }

        public static string TranslateLiteral(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return text ?? "";

            string code = NormalizeLanguageCode(DataManager.Data.UiConfig.LanguageCode);
            AstraLanguageFile? language = LoadLanguage(code);
            return language?.Literals.TryGetValue(text, out string? translated) == true
                ? translated
                : text;
        }

        public static void ApplyToOpenWindows()
        {
            if (System.Windows.Application.Current == null)
                return;

            foreach (Window window in System.Windows.Application.Current.Windows)
                ApplyToVisualTree(window);
        }

        public static void ApplyToVisualTree(DependencyObject root)
        {
            if (root is Window window && !string.IsNullOrWhiteSpace(window.Title))
                window.Title = TranslateLiteral(window.Title);

            if (root is TextBlock textBlock && !BindingOperations.IsDataBound(textBlock, TextBlock.TextProperty))
                TranslateInlines(textBlock.Inlines);

            if (root is ContentControl contentControl &&
                !BindingOperations.IsDataBound(contentControl, ContentControl.ContentProperty) &&
                contentControl.Content is string content)
            {
                contentControl.Content = TranslateLiteral(content);
            }

            if (root is HeaderedItemsControl headeredItemsControl &&
                !BindingOperations.IsDataBound(headeredItemsControl, HeaderedItemsControl.HeaderProperty) &&
                headeredItemsControl.Header is string header)
            {
                headeredItemsControl.Header = TranslateLiteral(header);
            }

            if (root is FrameworkElement element && element.ToolTip is string toolTip)
                element.ToolTip = TranslateLiteral(toolTip);

            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
                ApplyToVisualTree(VisualTreeHelper.GetChild(root, i));
        }

        private static void OnLocalizedViewLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is not DependencyObject root || sender is not DispatcherObject dispatcherObject)
                return;

            dispatcherObject.Dispatcher.BeginInvoke(
                new Action(() => ApplyToVisualTree(root)),
                DispatcherPriority.ContextIdle);
        }

        private static void TranslateInlines(InlineCollection inlines)
        {
            // Updating a Run can rebuild WPF's InlineCollection, so iterate a stable snapshot.
            foreach (Inline inline in inlines.Cast<Inline>().ToList())
            {
                if (inline is Run run && !BindingOperations.IsDataBound(run, Run.TextProperty))
                {
                    string translated = TranslateLiteral(run.Text);
                    if (!string.Equals(translated, run.Text, StringComparison.Ordinal))
                        run.Text = translated;
                }
                else if (inline is Span span)
                    TranslateInlines(span.Inlines);
            }
        }

        public static string NormalizeLanguageCode(string? code)
        {
            string clean = (code ?? "").Trim();
            return SafeLanguageCode.IsMatch(clean) ? clean : "en";
        }

        public static List<AstraLanguageOption> GetAvailableLanguages()
        {
            EnsureLanguageFiles();

            List<AstraLanguageOption> languages = new();
            foreach (string file in Directory.EnumerateFiles(LanguagesDirectory, "*.json"))
            {
                AstraLanguageFile? language = TryReadLanguageFile(file);
                if (language == null)
                    continue;

                string code = NormalizeLanguageCode(language.Code);
                languages.Add(new AstraLanguageOption
                {
                    Code = code,
                    Name = string.IsNullOrWhiteSpace(language.Name) ? code : language.Name.Trim(),
                    FilePath = file
                });
            }

            return languages
                .GroupBy(item => item.Code, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .OrderBy(item => item.Code.Equals("en", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static string T(string key, string fallback)
        {
            string code = NormalizeLanguageCode(DataManager.Data.UiConfig.LanguageCode);
            return TFor(code, key, fallback, DataManager.Data.SelectedPersona);
        }

        public static string Format(string key, string fallback, params object[] args)
        {
            string format = T(key, fallback);
            try
            {
                return string.Format(CultureInfo.CurrentCulture, format, args);
            }
            catch (FormatException)
            {
                return string.Format(CultureInfo.CurrentCulture, fallback, args);
            }
        }

        public static string TFor(string languageCode, string key, string fallback, string? persona = null)
        {
            string code = NormalizeLanguageCode(languageCode);
            AstraLanguageFile? selected = LoadLanguage(code);
            if (TryGetPersonaValue(selected, persona, key, out string? personaValue))
                return personaValue;

            if (selected?.Strings.TryGetValue(key, out string? value) == true && !string.IsNullOrWhiteSpace(value))
                return value;

            AstraLanguageFile? english = code.Equals("en", StringComparison.OrdinalIgnoreCase) ? selected : LoadLanguage("en");
            if (TryGetPersonaValue(english, persona, key, out string? englishPersonaValue))
                return englishPersonaValue;

            if (english?.Strings.TryGetValue(key, out string? englishValue) == true && !string.IsNullOrWhiteSpace(englishValue))
                return englishValue;

            return fallback;
        }

        private static bool TryGetPersonaValue(AstraLanguageFile? language, string? persona, string key, out string value)
        {
            value = "";
            if (language == null || string.IsNullOrWhiteSpace(persona))
                return false;

            if (!language.Personas.TryGetValue(persona.Trim(), out Dictionary<string, string>? personaStrings))
                return false;

            return personaStrings.TryGetValue(key, out value!) && !string.IsNullOrWhiteSpace(value);
        }

        private static AstraLanguageFile? LoadLanguage(string code)
        {
            code = NormalizeLanguageCode(code);
            if (Cache.TryGetValue(code, out AstraLanguageFile? cached))
                return cached;

            string path = Path.Combine(LanguagesDirectory, $"{code}.json");
            AstraLanguageFile? language = TryReadLanguageFile(path);
            if (language != null)
                Cache[code] = language;

            return language;
        }

        private static AstraLanguageFile? TryReadLanguageFile(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return null;

                AstraLanguageFile? language = JsonSerializer.Deserialize<AstraLanguageFile>(File.ReadAllText(path), JsonOptions);
                if (language == null)
                    return null;

                language.Code = NormalizeLanguageCode(language.Code);
                language.Name = string.IsNullOrWhiteSpace(language.Name) ? language.Code : language.Name.Trim();
                language.Strings = language.Strings == null
                    ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, string>(language.Strings, StringComparer.OrdinalIgnoreCase);
                language.Literals = language.Literals == null
                    ? new Dictionary<string, string>(StringComparer.Ordinal)
                    : new Dictionary<string, string>(language.Literals, StringComparer.Ordinal);
                language.Personas = NormalizePersonaStrings(language.Personas);
                return language;
            }
            catch
            {
                return null;
            }
        }

        private static void SeedLanguageFile(AstraLanguageFile defaults)
        {
            string path = Path.Combine(LanguagesDirectory, $"{NormalizeLanguageCode(defaults.Code)}.json");
            AstraLanguageFile? existingLanguage = TryReadLanguageFile(path);
            bool isNewFile = existingLanguage == null;
            AstraLanguageFile language = existingLanguage ?? new AstraLanguageFile { Code = defaults.Code, Name = defaults.Name };
            bool changed = false;

            if (isNewFile || string.IsNullOrWhiteSpace(language.Code) || language.Code == "en" && !defaults.Code.Equals("en", StringComparison.OrdinalIgnoreCase))
            {
                language.Code = defaults.Code;
                changed = true;
            }

            if (isNewFile || string.IsNullOrWhiteSpace(language.Name))
            {
                language.Name = defaults.Name;
                changed = true;
            }

            language.Strings ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach ((string key, string value) in defaults.Strings)
            {
                if (language.Strings.ContainsKey(key))
                    continue;

                language.Strings[key] = value;
                changed = true;
            }

            language.Literals ??= new Dictionary<string, string>(StringComparer.Ordinal);
            foreach ((string literal, string value) in defaults.Literals)
            {
                if (language.Literals.ContainsKey(literal))
                    continue;

                language.Literals[literal] = value;
                changed = true;
            }

            language.Personas = NormalizePersonaStrings(language.Personas);
            foreach ((string persona, Dictionary<string, string> defaultPersonaStrings) in defaults.Personas)
            {
                if (!language.Personas.TryGetValue(persona, out Dictionary<string, string>? personaStrings))
                {
                    personaStrings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    language.Personas[persona] = personaStrings;
                    changed = true;
                }

                foreach ((string key, string value) in defaultPersonaStrings)
                {
                    if (personaStrings.ContainsKey(key))
                        continue;

                    personaStrings[key] = value;
                    changed = true;
                }
            }

            if (!File.Exists(path) || changed)
                File.WriteAllText(path, JsonSerializer.Serialize(language, JsonOptions));
        }

        private static Dictionary<string, Dictionary<string, string>> NormalizePersonaStrings(
            Dictionary<string, Dictionary<string, string>>? source)
        {
            var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            if (source == null)
                return result;

            foreach ((string persona, Dictionary<string, string>? values) in source)
            {
                if (string.IsNullOrWhiteSpace(persona))
                    continue;

                result[persona.Trim()] = values == null
                    ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, string>(values, StringComparer.OrdinalIgnoreCase);
            }

            return result;
        }

        private static Dictionary<string, string> BuildDefaultLiterals(string languageCode)
        {
            (string English, string Vietnamese)[] pairs =
            {
                ("Close", "Đóng"),
                ("Help", "Trợ giúp"),
                ("Cancel", "Hủy"),
                ("Save", "Lưu"),
                ("Today", "Hôm nay"),
                ("Jump", "Đi đến"),
                ("Year", "Năm"),
                ("Month", "Tháng"),
                ("Loading...", "Đang tải..."),
                ("Settings", "Cài đặt"),
                ("Appearance", "Giao diện"),
                ("Dashboard", "Bảng điều khiển"),
                ("Wardrobe", "Tủ đồ"),
                ("Language", "Ngôn ngữ"),
                ("Notifications", "Thông báo"),
                ("Memory", "Trí nhớ"),
                ("System", "Hệ thống"),
                ("Agent", "Trợ lý tác vụ"),
                ("Persona", "Tính cách"),
                ("Provider", "Nhà cung cấp"),
                ("Model", "Mô hình"),
                ("API Key", "Khóa API"),
                ("Custom Model", "Mô hình tùy chỉnh"),
                ("System Prompt", "Lời nhắc hệ thống"),
                ("Physics", "Vật lý"),
                ("Preset", "Thiết lập sẵn"),
                ("Display Time", "Thời gian hiển thị"),
                ("Size", "Kích thước"),
                ("Calendar", "Lịch"),
                ("Tasks", "Công việc"),
                ("Notes", "Ghi chú"),
                ("Canvas", "Bảng vẽ"),
                ("Pomodoro", "Pomodoro"),
                ("AI Settings", "Cài đặt AI"),
                ("Agent Settings", "Cài đặt trợ lý tác vụ"),
                ("Memory Settings", "Cài đặt trí nhớ"),
                ("Notification Settings", "Cài đặt thông báo"),
                ("System Settings", "Cài đặt hệ thống"),
                ("Account Cloud", "Tài khoản đám mây"),
                ("Astra Settings", "Cài đặt Astra"),
                ("Astra Cosmeris Settings", "Cài đặt Astra Cosmeris"),
                ("<< BACK TO HOME", "<< VỀ TRANG CHỦ"),
                ("Choose how Astra talks, then tune the prompt by hand.", "Chọn cách Astra trò chuyện, rồi tự tinh chỉnh lời nhắc."),
                ("Provider and model live here. Pick carefully so Astra answers from the right orbit.", "Nhà cung cấp và mô hình nằm ở đây. Hãy chọn kỹ để Astra trả lời từ đúng quỹ đạo."),
                ("Saved facts Astra can use in chat.", "Những điều Astra đã ghi nhớ để dùng khi trò chuyện."),
                ("Keep reminders visible without making Astra noisy.", "Giữ lời nhắc dễ thấy mà không làm Astra trở nên ồn ào."),
                ("Tune the tiny desktop Astra motion and size.", "Tinh chỉnh chuyển động và kích thước của Astra nhỏ trên màn hình."),
                ("Dangerous options live here. Please use with caution.", "Các tùy chọn nguy hiểm nằm ở đây. Hãy sử dụng cẩn thận."),
                ("Choose layouts, language files, and onboarding test options.", "Chọn bố cục, tệp ngôn ngữ và tùy chọn thử phần làm quen."),
                ("Pick an icon, and I will open that settings page.", "Chọn một biểu tượng, Astra sẽ mở trang cài đặt tương ứng."),
                ("Play a soft sound when a reminder appears", "Phát âm thanh nhẹ khi lời nhắc xuất hiện"),
                ("Use Windows scheduled notifications for calendar reminders", "Dùng thông báo theo lịch của Windows cho lời nhắc lịch"),
                ("Spawn tomato timer for chat timer/Pomodoro requests", "Mở đồng hồ cà chua cho yêu cầu hẹn giờ hoặc Pomodoro trong chat"),
                ("Allow external services only when Astra tools are not enough", "Chỉ cho phép dịch vụ bên ngoài khi công cụ Astra không đủ"),
                ("Allow Astra to search, open, and read safe user files", "Cho phép Astra tìm, mở và đọc tệp người dùng an toàn"),
                ("Allow Astra to create and edit safe text/code files", "Cho phép Astra tạo và sửa tệp văn bản hoặc mã an toàn"),
                ("Ask in chat before file writes", "Hỏi trong chat trước khi ghi tệp"),
                ("Create backups before editing files", "Tạo bản sao lưu trước khi sửa tệp"),
                ("Allow Astra to run safe local commands", "Cho phép Astra chạy lệnh cục bộ an toàn"),
                ("Ask in chat before running commands", "Hỏi trong chat trước khi chạy lệnh"),
                ("Ask in chat before project builds", "Hỏi trong chat trước khi build dự án"),
                ("Reminder lead minutes", "Số phút nhắc trước"),
                ("Balanced (Default)", "Cân bằng (Mặc định)"),
                ("Slippery, bouncy", "Trơn trượt, nảy mạnh"),
                ("Heavy, quick stop", "Nặng, dừng nhanh"),
                ("Throw Speed", "Tốc độ ném"),
                ("Fall Acceleration", "Gia tốc rơi"),
                ("Collision Boost", "Tăng tốc khi va chạm"),
                ("Boost Timer", "Thời gian tăng tốc"),
                ("Motion changes apply to the tiny desktop Astra.", "Thay đổi chuyển động áp dụng cho Astra nhỏ trên màn hình."),
                ("TEST NOTICE", "THỬ THÔNG BÁO"),
                ("SAVE SETTINGS", "LƯU CÀI ĐẶT"),
                ("Clear Chat History", "Xóa lịch sử chat"),
                ("Remove saved Big Chat history.", "Xóa lịch sử Big Chat đã lưu."),
                ("Restore Default Settings", "Khôi phục cài đặt mặc định"),
                ("Reset settings while keeping user data.", "Đặt lại cài đặt nhưng vẫn giữ dữ liệu người dùng."),
                ("Meet Astra From The Start", "Gặp lại Astra từ đầu"),
                ("Forget local data and restart first-run setup.", "Xóa dữ liệu cục bộ và khởi động lại phần thiết lập ban đầu."),
                ("Language files live in AppData. Edit them by hand or add a new json file.", "Tệp ngôn ngữ nằm trong AppData. Bạn có thể sửa trực tiếp hoặc thêm tệp JSON mới."),
                ("Open language folder", "Mở thư mục ngôn ngữ"),
                ("Reload languages", "Tải lại ngôn ngữ"),
                ("Onboarding test state", "Trạng thái thử phần làm quen"),
                ("Preview onboarding", "Xem thử phần làm quen"),
                ("Replay next launch", "Chạy lại ở lần mở sau"),
                ("Current state: completed", "Trạng thái hiện tại: đã hoàn thành"),
                ("Cloud sync is idle.", "Đồng bộ đám mây đang chờ."),
                ("Not signed in", "Chưa đăng nhập"),
                ("Connect Astra Desktop and AstraLite to the same Supabase project.", "Kết nối Astra Desktop và AstraLite vào cùng một dự án Supabase."),
                ("Supabase URL", "URL Supabase"),
                ("Anon Key", "Khóa ẩn danh"),
                ("Email", "Email"),
                ("Password", "Mật khẩu"),
                ("SIGN IN", "ĐĂNG NHẬP"),
                ("SIGN UP", "ĐĂNG KÝ"),
                ("SYNC NOW", "ĐỒNG BỘ NGAY"),
                ("SAVE CLOUD", "LƯU ĐÁM MÂY"),
                ("Sign out from cloud", "Đăng xuất khỏi đám mây"),
                ("Astra Dashboard", "Bảng điều khiển Astra"),
                ("Close dashboard", "Đóng bảng điều khiển"),
                ("Astra Cosmeris Chat", "Trò chuyện Astra Cosmeris"),
                ("New chat", "Chat mới"),
                ("Add friend", "Thêm bạn"),
                ("Send", "Gửi"),
                ("Ready", "Sẵn sàng"),
                ("Talking now", "Đang trò chuyện"),
                ("You", "Bạn"),
                ("Pending messages", "Tin nhắn chờ"),
                ("Choose someone to start a new conversation.", "Chọn một người để mở cuộc trò chuyện mới."),
                ("Attach a file or image", "Gửi tệp hoặc ảnh"),
                ("Sent file", "Đã gửi tệp"),
                ("Show/hide list", "Ẩn/hiện danh sách"),
                ("Maximize / restore", "Phóng to / khôi phục"),
                ("Minimize", "Thu nhỏ"),
                ("Daily List", "Danh sách trong ngày"),
                ("No events.", "Không có sự kiện nào."),
                ("🎉 EVENTS:", "🎉 SỰ KIỆN:"),
                ("📝 TASKS:", "📝 CÔNG VIỆC:"),
                ("Delete this event", "Xóa sự kiện này"),
                ("Event Entry", "Nhập sự kiện"),
                ("Event name:", "Tên sự kiện:"),
                ("Location:", "Địa điểm:"),
                ("Event type:", "Loại sự kiện:"),
                ("Repeat:", "Lặp lại:"),
                ("No repeat", "Không lặp"),
                ("Weekly", "Hàng tuần"),
                ("Monthly", "Hàng tháng"),
                ("Yearly", "Hàng năm"),
                ("Other", "Khác"),
                ("🎂 Birthday", "🎂 Sinh nhật"),
                ("💖 Anniversary", "💖 Kỉ niệm"),
                ("💼 Meeting", "💼 Cuộc họp"),
                ("🔥 Deadline", "🔥 Hạn chót"),
                ("💾 Save Event", "💾 Lưu sự kiện"),
                ("Task Entry", "Nhập công việc"),
                ("💾 Save Schedule", "💾 Lưu lịch trình"),
                ("Sticky Note", "Ghi chú nổi"),
                ("Focus", "Tập trung"),
                ("Break", "Nghỉ"),
                ("START FOCUS", "BẮT ĐẦU TẬP TRUNG"),
                ("Close checklist", "Đóng checklist"),
                ("✅ Open Checklist", "✅ Mở checklist"),
                ("❌ Exit Pomodoro", "❌ Thoát Pomodoro"),
                ("📝 Notes Overview", "📝 Tổng quan ghi chú"),
                ("Create New Note", "Tạo ghi chú mới"),
                ("Drag here to pin 📌", "Kéo vào đây để ghim 📌"),
                ("Astra Wardrobe", "Tủ đồ Astra"),
                ("Outfits", "Trang phục"),
                ("Preview pose. Pick outfit. Save.", "Xem trước tư thế. Chọn trang phục. Lưu lại."),
                ("Default", "Mặc định"),
                ("Maid", "Hầu gái"),
                ("Student", "Học sinh"),
                ("Sleepwear", "Đồ ngủ"),
                ("Winter", "Mùa đông"),
                ("SAVE AND WEAR", "LƯU VÀ MẶC"),
                ("Reminder", "Lời nhắc"),
                ("⏰ TIME TO WORK!", "⏰ ĐẾN GIỜ LÀM VIỆC!"),
                ("Notification", "Thông báo"),
                ("🔔 Notification", "🔔 Thông báo"),
                ("Content...", "Nội dung..."),
                ("Action 1", "Hành động 1"),
                ("Action 2", "Hành động 2"),
                ("📌 Pin", "📌 Ghim"),
                ("🔗 Detach", "🔗 Tách ra"),
                ("Startup Guide", "Hướng dẫn khởi động"),
                ("Tap to view a hint", "Nhấn để xem gợi ý"),
                ("✨ FINISH SETUP ✨", "✨ HOÀN TẤT THIẾT LẬP ✨"),
                ("Confirm", "Đồng ý"),
                ("Got it", "Đã hiểu"),
                ("Later", "Để sau"),
                ("Yes", "Đồng ý"),
                ("Close onboarding", "Đóng phần làm quen"),
                ("Jump through the calendar", "Đi nhanh đến một tháng"),
                ("Astra Command Palette", "Bảng lệnh Astra"),
                ("Type / for commands, + to add quickly, or ask Astra...", "Gõ / để mở lệnh, + để thêm nhanh, hoặc hỏi Astra..."),
                ("Attach a file or image", "Gửi file hoặc ảnh"),
                ("Choose someone to start a new conversation.", "Chọn người để mở cuộc trò chuyện mới."),
                ("Close dashboard", "Đóng dashboard"),
                ("📅 Date --/--/----", "📅 Ngày --/--/----"),
                ("🎉 EVENTS (EVENTS):", "🎉 SỰ KIỆN (EVENTS):"),
                ("📝 TASKS (TASKS):", "📝 CÔNG VIỆC (TASKS):"),
                ("🎉 Event date: --/--/----", "🎉 Sự kiện ngày: --/--/----"),
                ("Schedule for: --/--/----", "Lịch trình ngày: --/--/----"),
                ("ARE YOU REALLY LEAVING ME?!", "CẬU ĐỊNH BỎ TỚ THẬT À?!"),
                ("You still have unfinished work and unchecked tasks! I won't let you leave that easily!", "Cậu còn cả đống công việc chưa làm xong, đống task chưa tick kìa! Tớ sẽ không để cậu đi dễ dàng thế đâu!"),
                ("✨ I changed my mind (Stay with Astra)", "✨ Tớ lỡ tay (Ở lại với Astra)"),
                ("🏃 Leave anyway", "🏃 Thoát thật (Rời đi)"),
                ("Exit", "Thoát"),
                ("AI constellation", "Dòng sao AI"),
                ("Astra's AI constellation", "Dòng sao AI của Astra"),
                ("Choose the source, then let Astra keep a private key and model for each provider.", "Chọn nguồn ma lực, rồi để Astra tự giữ riêng chìa khóa và mẫu sao cho từng nhà cung cấp."),
                ("Provider:", "Nhà cung cấp:"),
                ("Model preset:", "Mẫu sao suy nghĩ:"),
                ("Custom model id:", "Mã model riêng:"),
                ("API Key (hidden while typing):", "API Key (ẩn khi nhập):"),
                ("Each provider keeps its own key. Switch away and back, and the old key remains in that provider's orbit.", "Mỗi nhà cung cấp có chìa khóa riêng. Đổi sang Gemini rồi quay lại Groq, chìa cũ vẫn nằm trong hộp sao của Groq."),
                ("Personality and voice", "Linh hồn và giọng nói"),
                ("Preset personality:", "Tính cách có sẵn:"),
                ("Current system prompt:", "System prompt hiện tại:"),
                ("Type your system prompt here...", "Nhập System Prompt của cậu vào đây..."),
                ("Astra's memory", "Trí nhớ của Astra"),
                ("Saved memories:", "Những mẩu nhớ đang được lưu lại:"),
                ("Gentle notifications", "Thông báo dịu mắt"),
                ("🔊 Play a soft alert for reminders", "🔊 Phát âm báo nhẹ khi có nhắc nhở"),
                ("Display time (seconds):", "Thời gian hiển thị (giây):"),
                ("Test Notification", "Test Thông Báo"),
                ("Allow external services when Astra's own tools are not enough", "Cho phép dùng dịch vụ ngoài khi Astra không đủ công cụ nội bộ"),
                ("Smol Astra physics", "Vật lý Smol Astra"),
                ("Smol Astra physics (Throwing):", "Vật lý Smol Astra (Ném văng):"),
                ("Slippery, bouncy (Fun)", "Trơn trượt, nảy mạnh (Vui nhộn)"),
                ("Heavy, quick stop (Serious)", "Nặng nề, nhanh dừng (Nghiêm túc)"),
                ("Boost duration", "Thời gian giữ tăng tốc"),
                ("Background and data", "Nền mộng và dữ liệu"),
                ("One action restores settings for quick repairs. The other returns Astra to your first meeting.", "Một nút chỉ dệt lại cài đặt để chữa lỗi nhanh. Nút còn lại đưa Astra về khoảnh khắc gặp cậu lần đầu."),
                ("🌐 AI constellation", "🌐 Dòng sao AI"),
                ("🎭 Personality", "🎭 Linh hồn"),
                ("💻 Background", "💻 Nền mộng"),
                ("🧠 Memory", "🧠 Trí nhớ"),
                ("🧹 Clear chat history", "🧹 Xóa lịch sử chat"),
                ("🪄 Restore default settings", "🪄 Dệt lại cài đặt mặc định"),
                ("💾 SAVE SETTINGS", "💾 LƯU BẢN KHẮC"),
                ("🎨 Modern Settings", "🎨 Cài đặt hiện đại"),
                ("🌙 Meet Astra once more time", "🌙 Gặp lại Astra từ đầu"),
                ("Astra Dressing Room", "Phòng Thay Đồ Astra"),
                ("✖ Close", "✖ Đóng"),
                ("✨ SAVE AND WEAR THIS OUTFIT ✨", "✨ LƯU VÀ MẶC BỘ NÀY ✨"),
                ("👗 COLLECTION", "👗 BỘ SƯU TẬP"),
                ("Idle", "Đứng yên"),
                ("Happy", "Vui vẻ"),
                ("Mad", "Tức giận"),
                ("Sitting", "Ngồi"),
                ("Thinking", "Suy nghĩ"),
                ("Working", "Làm việc"),
                ("⏰ WAKE UP AND WORK!!!", "⏰ DẬY LÀM VIỆC ĐI!!!"),
                ("Random chatter goes here...", "Lảm nhảm gì đó ở đây..."),
                ("Create New Note", "Tạo Note Mới"),
                ("Drag here to attach 📌", "Kéo thả vào đây để dính 📌"),
                ("Astra-native actions stay first: calendar, reminders, files, and safe local tools.", "Astra luôn ưu tiên lịch, lời nhắc, tệp và công cụ cục bộ an toàn của riêng mình."),
                ("Commands + Reminders", "Lệnh + Lời nhắc"),
                ("Timers + Files", "Hẹn giờ + Tệp"),
                ("Timer requests still go to Astra Calendar first. Extra launches stay optional.", "Yêu cầu hẹn giờ vẫn được ghi vào Lịch Astra trước. Việc mở thêm công cụ luôn là tùy chọn."),
                ("Stored as HasCompletedOnboarding in astra_database.json.", "Được lưu bằng HasCompletedOnboarding trong astra_database.json."),
                ("Delete memory", "Xóa ký ức"),
                ("Save memory", "Lưu ký ức"),
                ("Helpful", "Hữu ích"),
                ("Custom", "Tùy chỉnh"),
                ("Modern", "Hiện đại"),
                ("Classic", "Cổ điển"),
                ("Type Astra's system prompt here...", "Nhập lời nhắc hệ thống của Astra tại đây..."),
                ("Pomodoro Setup", "Thiết lập Pomodoro"),
                ("Canvas menu", "Menu bảng vẽ"),
                ("Draw softly. Pan freely.", "Vẽ nhẹ nhàng. Di chuyển tự do."),
                ("Pen", "Bút mực"),
                ("Marker", "Bút đánh dấu"),
                ("Highlighter", "Bút tô sáng"),
                ("Pencil", "Bút chì"),
                ("Calligraphy", "Bút thư pháp"),
                ("Erase", "Tẩy"),
                ("Select", "Chọn"),
                ("Pan", "Di chuyển"),
                ("Undo", "Hoàn tác"),
                ("Redo", "Làm lại"),
                ("Clear", "Xóa bảng"),
                ("Apply", "Áp dụng"),
                ("Brightness", "Độ sáng"),
                ("Opacity", "Độ trong suốt"),
                ("Zoom", "Thu phóng"),
                ("Center", "Căn giữa"),
                ("Full", "Toàn màn hình"),
                ("Side", "Thanh bên"),
                ("Pen ready", "Bút đã sẵn sàng"),
                ("Pen (1 / P)", "Bút mực (1 / P)"),
                ("Marker (2 / B / M)", "Bút đánh dấu (2 / B / M)"),
                ("Highlighter (3 / L)", "Bút tô sáng (3 / L)"),
                ("Pencil (4 / N)", "Bút chì (4 / N)"),
                ("Calligraphy (5 / C)", "Bút thư pháp (5 / C)"),
                ("Erase strokes (6 / E)", "Tẩy nét (6 / E)"),
                ("Pan canvas (7 / H, or hold Space)", "Di chuyển bảng vẽ (7 / H, hoặc giữ Space)"),
                ("Select ink (8 / V)", "Chọn nét mực (8 / V)"),
                ("Undo (Ctrl+Z)", "Hoàn tác (Ctrl+Z)"),
                ("Redo (Ctrl+Y / Ctrl+Shift+Z)", "Làm lại (Ctrl+Y / Ctrl+Shift+Z)"),
                ("Clear canvas", "Xóa bảng vẽ"),
                ("🧹 Clear canvas", "🧹 Xóa bảng vẽ"),
                ("Export PNG (Ctrl+S)", "Xuất PNG (Ctrl+S)"),
                ("💾 Export PNG", "💾 Xuất PNG"),
                ("Center view (Ctrl+0)", "Căn giữa khung nhìn (Ctrl+0)"),
                ("🎯 Center view", "🎯 Căn giữa khung nhìn"),
                ("Fullscreen (F11)", "Toàn màn hình (F11)"),
                ("⛶ Toggle fullscreen", "⛶ Bật/tắt toàn màn hình"),
                ("Hide/show sidebar (Tab)", "Ẩn/hiện thanh bên (Tab)"),
                ("🧰 Hide/show sidebar", "🧰 Ẩn/hiện thanh bên"),
                ("Upcoming events\nthis week", "Sự kiện sắp tới\ntrong tuần"),
                ("Due Dates\nUrgent", "Hạn chót\nkhẩn cấp"),
                ("Kind, Friendly", "Tử tế, thân thiện"),
                ("Strict, Disciplined", "Nghiêm khắc, kỷ luật"),
                ("Funny (like a close friend)", "Funny (như bạn thân)"),
                ("Cold but caring boss", "Tổng tài lạnh lùng mà quan tâm"),
                ("Funny (nhu ban than)", "Hài hước (như bạn thân)"),
                ("Tong tai lanh lung ma quan tam", "Tổng tài lạnh lùng mà quan tâm"),
                ("Astra Agent", "Trợ lý tác vụ Astra"),
                ("🤖 Agent", "🤖 Trợ lý tác vụ"),
                ("🤏 Smol Astra", "🤏 Astra nhỏ"),
                ("🤓 Nerd", "🤓 Mọt sách"),
                ("Smol Astra", "Astra nhỏ"),
                ("Chat actions use Astra Calendar first. Reminders and Pomodoro requests are saved there before Astra does anything else.", "Hành động trong chat luôn dùng Lịch Astra trước. Lời nhắc và Pomodoro được lưu ở đó trước khi Astra làm việc khác."),
                ("When tomato spawning is off, Astra still writes timed items to Calendar and uses the built-in reminder flow. File and command tools stay inside Desktop, Documents, Downloads, and source.", "Khi không tự mở đồng hồ cà chua, Astra vẫn ghi mục hẹn giờ vào Lịch và dùng luồng nhắc tích hợp. Công cụ tệp và lệnh chỉ hoạt động trong Desktop, Documents, Downloads và source."),
                ("🍅 Spawn tomato timer for chat timer/Pomodoro requests", "🍅 Mở đồng hồ cà chua cho yêu cầu hẹn giờ hoặc Pomodoro trong chat"),
                ("Advanced: throw speed multiplies release velocity; fall acceleration adds downward force each frame; collision boost opens a capped-speed window and then drains when time expires.", "Advanced: tốc độ nhân vận tốc lúc thả chuột; gia tốc rơi thêm lực xuống mỗi frame; tăng tốc khi va chạm mở một cửa sổ boost có giới hạn tốc độ, rồi tự giảm năng lượng khi hết giờ."),
                ("CURRENT: DEFAULT", "HIỆN TẠI: MẶC ĐỊNH"),
                ("CURRENT: GROQ", "HIỆN TẠI: GROQ"),
                ("Speech Bubble", "Bong bóng thoại"),
                ("Mark", "Đánh dấu"),
                ("Menu", "Menu"),
                ("Mon", "Thứ Hai"),
                ("Tue", "Thứ Ba"),
                ("Wed", "Thứ Tư"),
                ("Thu", "Thứ Năm"),
                ("Fri", "Thứ Sáu"),
                ("Sat", "Thứ Bảy"),
                ("Sun", "Chủ Nhật"),
                ("October", "Tháng Mười"),
                ("Astra stumbled a little", "Astra vấp một chút"),
                ("I wrote the error to crash.log so it can be fixed. The app will try to stay open instead of disappearing.", "Tớ đã ghi lỗi vào crash.log để sửa tiếp. App sẽ cố ở lại thay vì biến mất."),
                ("The menu stumbled", "Menu bị vấp"),
                ("I wrote the error to crash.log. Please try again after it is fixed.", "Tớ đã ghi lỗi vào crash.log. Thử lại sau khi tớ sửa nhé."),
                ("Delete conversation?", "Xóa cuộc trò chuyện?"),
                ("Delete event?", "Xóa sự kiện?"),
                ("Delete chat history?", "Xóa lịch sử chat?"),
                ("This action cannot be undone after saving.", "Hành động này không thể hoàn tác sau khi lưu."),
                ("Delete", "Xóa"),
                ("Keep", "Giữ lại"),
                ("Do it", "Làm nhé"),
                ("Wait", "Thôi"),
                ("Missing event name", "Thiếu tên sự kiện"),
                ("Please enter an event name first.", "Cậu phải nhập tên sự kiện chứ."),
                ("✨ Ding dong!", "✨ Ding dong!"),
                ("A test notification from Astra.", "Thông báo test từ Astra."),
                ("Settings saved", "Đã lưu cài đặt"),
                ("Astra saved the key and model for each provider in its own orbit.", "Astra đã giữ riêng API key và model cho từng provider trong quỹ đạo riêng rồi."),
                ("History cleared", "Đã dọn lịch sử"),
                ("Big Chat history was removed from Astra's data.", "Chat history đã được xóa khỏi dữ liệu Astra."),
                ("Restore default settings?", "Khôi phục cài đặt mặc định?"),
                ("Astra will restore default options for quick repairs while keeping API keys, chat history, memory, calendar, tasks, and your data.", "Astra sẽ đưa các tùy chọn về mặc định để chữa lỗi nhanh, nhưng vẫn giữ API keys, chat history, trí nhớ, lịch, task và dữ liệu của cậu."),
                ("Restore", "Khôi phục"),
                ("Keep current settings", "Giữ nguyên"),
                ("Settings restored", "Cài đặt đã được khôi phục"),
                ("Your data, API keys, and history are intact. Astra only restored the settings.", "Dữ liệu, API keys và lịch sử của cậu vẫn còn nguyên. Astra chỉ chỉnh lại phần cài đặt thôi."),
                ("Meet Astra from the start?", "Gặp lại Astra từ đầu?"),
                ("This choice removes all local data: API keys, chat history, memory, calendar, tasks, settings, and every saved trace. Astra Cosmeris will return to the first-meeting state.", "Lựa chọn này xóa toàn bộ dữ liệu địa phương: API keys, chat history, trí nhớ, lịch, task, cài đặt và mọi dấu vết đã lưu. Astra Cosmeris sẽ trở lại trạng thái lần đầu gặp cậu."),
                ("Meet again from the start", "Gặp lại từ đầu"),
                ("Stay", "Ở lại"),
                ("Final confirmation", "Xác nhận lần cuối"),
                ("This cannot be undone. After this step, Astra will start again from zero.", "Không thể hoàn tác. Sau bước này, Astra sẽ bắt đầu lại từ con số không."),
                ("Delete everything", "Xóa tất cả"),
                ("Stop", "Dừng lại"),
                ("Big Chat could not open", "Big Chat chưa mở được"),
                ("I wrote the error to crash.log and cleared the stuck state. Please try opening it again.", "Tớ đã ghi lỗi vào crash.log và tự gỡ trạng thái bị kẹt. Cậu thử mở lại giúp tớ nhé."),
                ("Cloud settings saved", "Đã lưu cài đặt đám mây"),
                ("Supabase URL and anon key were saved with local protection.", "URL Supabase và khóa ẩn danh đã được lưu với bảo vệ cục bộ."),
                ("Signed out", "Đã đăng xuất"),
                ("Astra Desktop is disconnected from Supabase on this device.", "Astra Desktop đã ngắt kết nối Supabase trên thiết bị này."),
                ("Cloud sync failed", "Đồng bộ đám mây thất bại"),
                ("Start Pomodoro?", "Bắt đầu Pomodoro?"),
                ("Start", "Bắt đầu"),
                ("Not yet", "Khoan"),
                ("⏰ Time is up!", "⏰ Hết giờ rồiii!"),
                ("Your timer has finished counting down!", "Đồng hồ hẹn giờ của cậu đã đếm xong!"),
                ("Clear canvas?", "Xóa canvas?"),
                ("Clear every current stroke? This part cannot be undone after Astra closes.", "Xóa toàn bộ nét vẽ hiện tại? Sau khi đóng Astra thì không thể hoàn tác phần này."),
                ("Canvas is empty", "Canvas còn trống"),
                ("There are no strokes to export as PNG.", "Chưa có nét vẽ nào để xuất PNG."),
                ("PNG exported", "Đã xuất PNG"),
                ("The drawing was saved.", "Bức vẽ đã được lưu lại."),
                ("Astra is thinking. I'll be right back~", "Astra đang suy nghĩ, tớ sẽ quay lại ngay~"),
                ("Choose a file or image to send", "Chọn tệp hoặc ảnh để gửi"),
                ("Please confirm that you can see this image and briefly describe what is visible.", "Hãy xác nhận rằng cậu nhìn thấy ảnh này và mô tả ngắn gọn nội dung trong ảnh."),
                ("Add-friend support will connect to the account system later.", "Thêm bạn sẽ được nối vào hệ thống tài khoản sau."),
                ("There are no pending messages.", "Chưa có tin nhắn chờ."),
                ("Talking now", "Đang trò chuyện"),
                ("Choose someone to message", "Chọn người để nhắn"),
                ("Rename conversation", "Đổi tên cuộc trò chuyện"),
                ("Delete conversation", "Xóa cuộc trò chuyện"),
                ("Rename alias", "Đổi bí danh"),
                ("Pin this person", "Ghim người này"),
                ("Mute notifications", "Tắt thông báo"),
                ("View profile", "Xem hồ sơ"),
                ("Delete friend", "Xóa bạn"),
                ("Block", "Chặn"),
                ("Change my background...", "Đổi nền phía mình..."),
                ("Change both backgrounds...", "Đổi nền cả hai phía..."),
                ("Clear chat background", "Xóa nền chat"),
                ("Copy message", "Sao chép tin nhắn"),
                ("Delete message", "Xóa tin nhắn"),
                ("Astra was pinned in the list.", "Astra đã được ghim trong danh sách."),
                ("Astra-specific notifications will connect to the account system later.", "Thông báo riêng cho Astra sẽ được nối vào hệ thống account sau."),
                ("Astra's profile will open here when the friends/account module is ready.", "Hồ sơ Astra sẽ mở tại đây khi module friends/account sẵn sàng."),
                ("Astra is the app's default person and cannot be removed from the list.", "Astra là người mặc định của app nên không thể xóa khỏi danh sách."),
                ("Astra cannot be blocked in this internal build.", "Không thể chặn Astra trong bản nội bộ này."),
                ("Rename chat", "Đổi tên chat"),
                ("New name for this conversation:", "Tên mới cho cuộc trò chuyện này:"),
                ("Conversation renamed.", "Đã đổi tên cuộc trò chuyện."),
                ("Conversation deleted.", "Đã xóa cuộc trò chuyện."),
                ("Message deleted.", "Đã xóa tin nhắn."),
                ("What would you like to call Astra in Big Chat?", "Cậu muốn gọi Astra là gì trong Big Chat?"),
                ("Alias changed.", "Đã đổi bí danh."),
                ("Choose a background image for Big Chat", "Chọn ảnh nền cho Big Chat"),
                ("Background changed for both sides.", "Đã đổi nền cho cả hai phía."),
                ("My background changed.", "Đã đổi nền phía mình."),
                ("Chat background cleared.", "Đã xóa nền chat."),
                ("👗 Wardrobe", "👗 Tủ đồ"),
                ("💬 Big Chat", "💬 Trò chuyện lớn"),
                ("🗂️ Dashboard", "🗂️ Bảng điều khiển"),
                ("🍅 Pomodoro", "🍅 Pomodoro"),
                ("⚙️ Settings", "⚙️ Cài đặt"),
                ("✨ Toggle Smol Astra", "✨ Bật/tắt Smol Astra"),
                ("✨ Return Astra to normal", "✨ Đưa Astra về bình thường"),
                ("🚪 Exit Astra", "🚪 Thoát Astra"),
                ("❌ Exit", "❌ Thoát"),
                ("🤏 Smol Astra", "🤏 Astra thu nhỏ"),
                ("📝 Add task", "📝 Thêm công việc"),
                ("🎉 Add event", "🎉 Thêm sự kiện"),
                ("🗑️ Delete task permanently", "🗑️ Xóa công việc vĩnh viễn"),
                ("❌ Mark complete", "❌ Đánh dấu hoàn thành"),
                ("➕ Create subtask", "➕ Tạo công việc con"),
                ("⏳ STARTING...", "⏳ ĐANG KHỞI ĐỘNG..."),
                ("📌 Unpin", "📌 Bỏ ghim"),
                ("📌 Pin", "📌 Ghim"),
                ("🔗 Attach", "🔗 Gắn vào"),
                ("🔗 Detach", "🔗 Tách ra"),
                ("New note...", "Ghi chú mới..."),
                ("Canvas centered", "Đã căn giữa bảng vẽ"),
                ("Eraser ready", "Tẩy đã sẵn sàng"),
                ("Hand mode: drag the paper", "Chế độ bàn tay: kéo trang giấy"),
                ("Select mode", "Chế độ chọn"),
                ("Undo", "Hoàn tác"),
                ("Redo", "Làm lại"),
                ("Sidebar toggled", "Đã bật/tắt thanh bên"),
                ("Fullscreen toggled", "Đã bật/tắt toàn màn hình"),
                ("Canvas cleared", "Đã xóa bảng vẽ"),
                ("Moon Prism palette unlocked.", "Đã mở khóa bảng màu Moon Prism."),
                ("Click on Astra to ask for help", "Nhấn vào Astra để hỏi trợ giúp"),
                ("ADD MEMORY", "THÊM KÝ ỨC"),
                ("Write something Astra should remember long term.", "Viết điều Astra nên ghi nhớ lâu dài."),
                ("Maximum year: 9999", "Năm tối đa: 9999"),
                ("No notes yet.\nPress + to create the first one.", "Chưa có ghi chú nào.\nNhấn + để tạo ghi chú đầu tiên."),
                ("No tasks are due this week.\nTasks appear here when their date is close.", "Không có công việc nào đến hạn tuần này.\nCông việc sẽ xuất hiện khi ngày thực hiện đến gần."),
                ("One task per line, for example:\nBuy groceries\n+15 Start stretching\n08:30 Join the meeting\n[14:00] Submit the report", "Mỗi dòng là một công việc, ví dụ:\nMua thực phẩm\n+15 Bắt đầu giãn cơ\n08:30 Tham gia cuộc họp\n[14:00] Gửi báo cáo")
            };

            bool vietnamese = NormalizeLanguageCode(languageCode).Equals("vi", StringComparison.OrdinalIgnoreCase);
            Dictionary<string, string> result = new(StringComparer.Ordinal);
            foreach ((string english, string vietnameseText) in pairs)
            {
                result[english] = vietnamese ? vietnameseText : english;
                result[vietnameseText] = vietnamese ? vietnameseText : english;
            }

            return result;
        }

        private static AstraLanguageFile CreateEnglishDefaults()
        {
            return new AstraLanguageFile
            {
                Code = "en",
                Name = "English",
                Literals = BuildDefaultLiterals("en"),
                Strings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["settings.appearance.enable_wardrobe"] = "Enable Changing Astra Clothes",
                    ["runtime.smol.hit.ow"] = "Ow!",
                    ["runtime.smol.hit.ouch"] = "Ouch!",
                    ["runtime.smol.hit.hurts"] = "That hurt!",
                    ["runtime.smol.hit.help"] = "Help!",
                    ["wardrobe.disabled.title"] = "Wardrobe is disabled",
                    ["wardrobe.disabled.body"] = "Turn on Enable Changing Astra Clothes in Appearance settings first.",
                    ["settings.appearance.title"] = "Appearance",
                    ["settings.appearance.subtitle"] = "Choose layouts, language files, and onboarding test options.",
                    ["settings.appearance.dashboard"] = "Dashboard",
                    ["settings.appearance.wardrobe"] = "Wardrobe",
                    ["settings.appearance.settings"] = "Settings",
                    ["settings.appearance.language"] = "Language",
                    ["settings.appearance.language_hint"] = "Language files live in AppData. Edit them by hand or add a new json file.",
                    ["settings.appearance.open_language_folder"] = "Open language folder",
                    ["settings.appearance.reload_languages"] = "Reload languages",
                    ["settings.appearance.onboarding"] = "Onboarding test state",
                    ["settings.appearance.onboarding_hint"] = "Stored as HasCompletedOnboarding in astra_database.json.",
                    ["settings.appearance.onboarding_done"] = "Current state: completed",
                    ["settings.appearance.onboarding_not_done"] = "Current state: not completed",
                    ["settings.appearance.preview_onboarding"] = "Preview onboarding",
                    ["settings.appearance.replay_next_launch"] = "Replay next launch",
                    ["settings.save.title"] = "Saved settings",
                    ["settings.save.body"] = "Astra saved the new settings.",
                    ["settings.ai.title"] = "AI Settings",
                    ["settings.ai.subtitle"] = "Provider and model form Astra's core. Choose both carefully for stable answers.",
                    ["settings.ai.provider"] = "Provider",
                    ["settings.ai.model"] = "Model",
                    ["settings.ai.custom_model"] = "Custom Model",
                    ["settings.ai.api_key"] = "API Key",
                    ["settings.ai.api_hint"] = "Each provider keeps its own API key, even when you switch away and come back.",
                    ["settings.persona.title"] = "Personality and voice",
                    ["settings.persona.label"] = "Preset personality:",
                    ["settings.persona.system_prompt"] = "Current system prompt:",
                    ["settings.system.title"] = "System and data",
                    ["settings.system.subtitle"] = "Restore settings for quick repairs, or meet Astra from the start with a clean local profile.",
                    ["settings.save.button"] = "SAVE SETTINGS",
                    ["settings.current"] = "CURRENT: {0}",
                    ["settings.ai.custom_hint"] = "Choose Custom to enter a model id below. Leave it empty to use Astra's recommendation.",
                    ["settings.cloud.signed_in_as"] = "Signed in as {0}",
                    ["settings.cloud.last_sync"] = "Last sync: {0:g}",
                    ["settings.cloud.working"] = "Working with Supabase...",
                    ["onboarding.brand.astra"] = "Astra",
                    ["onboarding.brand.cosmeris"] = "Cosmeris",
                    ["onboarding.click_astra"] = "Click Astra to continue",
                    ["onboarding.close"] = "Close onboarding",
                    ["onboarding.page.1.title"] = "Hi",
                    ["onboarding.page.1.body"] = "It's Astra here, your new friend!",
                    ["onboarding.page.2.title"] = "First of all...",
                    ["onboarding.page.2.body"] = "May I ask which language we should use to talk with each other?",
                    ["onboarding.language.english"] = "English",
                    ["onboarding.language.vietnamese"] = "Vietnamese",
                    ["onboarding.page.3.title"] = "Got it!",
                    ["onboarding.page.3.body"] = "We're lucky. We already speak the same language!",
                    ["onboarding.page.4.title"] = "Let me introduce myself!",
                    ["onboarding.page.4.body"] = "I am Astra Cosmeris. I was born beyond the stars, but you can simply call me Astra.",
                    ["onboarding.page.5.title"] = "I can help with your day.",
                    ["onboarding.page.5.body"] = "I can chat, remember notes, keep an eye on plans, and gently remind you about the important things in life.",
                    ["onboarding.page.6.title"] = "We'll learn together.",
                    ["onboarding.page.6.body"] = "I won't always be flawless, but I can adapt to the way you like to work. The more we spend time together, the better I can support you.",
                    ["onboarding.page.7.title"] = "One more thing...",
                    ["onboarding.page.7.body"] = "I still don't know your name. How can Astra call you?",
                    ["onboarding.name.placeholder"] = "Enter your name",
                    ["onboarding.page.8.title"] = "Would you like to configure my core?",
                    ["onboarding.page.8.body"] = "A small AI setup controls how I think and answer. You can do it now or leave it for later.",
                    ["onboarding.choice.yes"] = "Yes",
                    ["onboarding.choice.later"] = "Later",
                    ["onboarding.page.9.yes.title"] = "Thank you!",
                    ["onboarding.page.9.yes.body"] = "I'll guide you through the quick setup. Nothing is saved until we finish.",
                    ["onboarding.page.9.later.title"] = "No worries!",
                    ["onboarding.page.9.later.body"] = "We can configure AI later in Settings. Astra still works as a desktop companion without it.",
                    ["onboarding.page.10.title"] = "Let's tune my core.",
                    ["onboarding.ai.provider"] = "Provider",
                    ["onboarding.ai.model"] = "Model",
                    ["onboarding.ai.api_key"] = "API key",
                    ["onboarding.ai.api_placeholder"] = "Paste an API key, or leave this empty for later",
                    ["onboarding.page.11.title"] = "All set!",
                    ["onboarding.page.11.body"] = "Our first little agreement is complete. Shall we begin the journey together?",
                    ["onboarding.validation.name.title"] = "Just one tiny thing",
                    ["onboarding.validation.name.body"] = "Tell Astra what to call you first.",
                    ["onboarding.validation.choice.title"] = "Choose what feels right",
                    ["onboarding.validation.choice.body"] = "Pick Yes or Later, then click Astra.",
                    ["onboarding.presentation.click_astra"] = "Click on Astra to continue",
                    ["onboarding.presentation.page.1.title"] = "Hii",
                    ["onboarding.presentation.page.1.body"] = "IT'S ASTRA HERE,\nYOUR NEW FRIEND!",
                    ["onboarding.presentation.page.2.title"] = "First of all,",
                    ["onboarding.presentation.page.2.body"] = "May I ask you about the\nlanguage we can use to\ncommunicate?",
                    ["onboarding.presentation.page.3.title"] = "Got it!",
                    ["onboarding.presentation.page.3.body"] = "It is really really\nlucky as we share\nthe same language!",
                    ["onboarding.presentation.page.4.title"] = "Let's me introduce myself!",
                    ["onboarding.presentation.page.4.body"] = "I am Astra Cosmeris.\nI was born beyond the stars; you\nmay simply refer to me as Astra.",
                    ["onboarding.presentation.page.5.title"] = "",
                    ["onboarding.presentation.page.5.body"] = "Astra can do things for you.\nI can talk, I can memorize, I can\ntrack your plan, and announce the\nimportant things in life.",
                    ["onboarding.presentation.page.6.title"] = "",
                    ["onboarding.presentation.page.6.body"] = "Even though I am not flawless,\nI can change in the way you like.\nThe more I talk to you, the more\nthings I learn from you.\nPlease guide me; I will also\naccompany you through life.",
                    ["onboarding.presentation.page.7.title"] = "",
                    ["onboarding.presentation.page.7.body"] = "I think that is enough for me.\nWe will learn about each other later.\nI still don't know your name yet.\nHow may I call you?",
                    ["onboarding.presentation.page.8.title"] = "",
                    ["onboarding.presentation.page.8.body"] = "Would you like to\nconfigure my ‘core’? It is a\nstar that lives inside me. How I\nthink and answer depends on it.",
                    ["onboarding.presentation.page.9.yes.title"] = "",
                    ["onboarding.presentation.page.9.yes.body"] = "Yes, thank you so much!\nLet me guide you through\nthe config.",
                    ["onboarding.presentation.page.9.later.title"] = "",
                    ["onboarding.presentation.page.9.later.body"] = "No worries. We can configure it\nlater in Astra Settings.",
                    ["onboarding.presentation.page.10.title"] = "",
                    ["onboarding.presentation.page.11.title"] = "",
                    ["onboarding.presentation.page.11.body"] = "Alright, our initial agreement\nis perfectly completed. Shall we\nstep into our journey together?",
                    ["guidance.help"] = "Help",
                    ["guidance.discovered"] = "Got it. Astra will remember that you found this.",
                    ["guidance.context.try"] = "Try right-clicking me.",
                    ["guidance.context.praise"] = "Nice, you found it!",
                    ["guidance.context.details"] = "This menu is the quickest way to open Dashboard, Big Chat, Settings, Wardrobe, and Smol Astra.",
                    ["guidance.calendar.try_today"] = "Try clicking today's calendar cell.",
                    ["guidance.calendar.praise_today"] = "Perfect. A day can hold tasks and events, and the small dots show what is already planned.",
                    ["guidance.calendar.try_tomato"] = "Now look for a tomato on my lap. See what happens when you click it.",
                    ["guidance.calendar.praise_tomato"] = "You found Pomodoro. The tomato on Dashboard is the quickest path back to focus setup.",
                    ["guidance.pomodoro.try_start"] = "Choose a focus and break length, then try starting the session.",
                    ["guidance.pomodoro.details"] = "During a session, the working Astra, tomato timer, and checklist stay together so your desktop remains focused.",
                    ["help.big_chat"] = "Big Chat keeps longer conversations, separate threads, people, images, and your chat background together. Use Enter to send and Ctrl+Enter for a new line.",
                    ["help.dashboard.calendar"] = "Click a day to add tasks or events. Existing plans appear as dots; click the month and year to jump, or choose the tomato to start Pomodoro.",
                    ["help.dashboard.tasks"] = "Tasks dated for this week appear here. Today and tomorrow are treated as urgent, while the remaining days stay in Upcoming.",
                    ["help.dashboard.canvas"] = "Canvas is a free space for brainstorming, sketching relationships, and turning an idea into something you can see.",
                    ["help.notes"] = "Notes are quick scraps of information. Press + to make one, edit it directly, or drag its card out of Dashboard to keep it floating on the desktop.",
                    ["help.pomodoro_setup"] = "Choose a focus length and a break length, then start. Astra will open the working pose, tomato timer, and checklist together.",
                    ["help.settings.ai"] = "Choose an AI provider, model, and API key here. Astra keeps a separate key and model for each provider.",
                    ["help.settings.persona"] = "Pick Astra's conversational style or edit the system prompt directly. Helpful is the calm default persona.",
                    ["help.settings.agent"] = "Agent permissions control which local actions Astra may perform and when Astra must ask before acting.",
                    ["help.settings.memory"] = "Review and edit what Astra remembers here. Remove individual memories when they are outdated or no longer useful.",
                    ["settings.memory.onboarding"] = "Finished onboarding",
                    ["settings.memory.tutorial"] = "Finished tutorial",
                    ["settings.memory.name"] = "User name",
                    ["settings.memory.user"] = "User memory",
                    ["settings.memory.auto"] = "Remembered automatically",
                    ["settings.memory.onboarding.detail"] = "Remove this memory to show onboarding on the next launch.",
                    ["settings.memory.tutorial.detail"] = "Remove this memory to reset all contextual tutorials.",
                    ["help.settings.notifications"] = "Control notification sound, duration, and scheduled reminder behavior here.",
                    ["help.settings.smol"] = "Physics presets update all Smol Astra motion sliders together; you can fine-tune the values afterward.",
                    ["help.settings.system"] = "System actions can clear chat, restore settings, or restart first-run setup. Destructive choices always ask for confirmation.",
                    ["help.settings.appearance"] = "Choose the Dashboard, Wardrobe, Settings design, and UI language. Save to apply the selection.",
                    ["help.settings.cloud"] = "Sign in here to sync supported tasks, events, notes, usage, and Pomodoro history with AstraLite.",
                    ["calendar.jump.title"] = "Jump through the calendar",
                    ["calendar.jump.month"] = "Month",
                    ["calendar.jump.year"] = "Year",
                    ["calendar.jump.today"] = "Today",
                    ["calendar.jump.cancel"] = "Cancel",
                    ["calendar.jump.go"] = "Jump",
                    ["runtime.morning.title"] = "🎉 Good morning!",
                    ["runtime.morning.body"] = "Today we have:\n{0}!",
                    ["runtime.chat.delete.body"] = "Delete \"{0}\" from Big Chat history?",
                    ["runtime.event.delete.body"] = "Delete '{0}' from the calendar? If it repeats, the whole series will be removed.",
                    ["runtime.pomodoro.start.body"] = "Start Pomodoro with {0} of focus and a {1}-minute break?",
                    ["runtime.date.title"] = "📅 Date {0:dd/MM/yyyy}",
                    ["runtime.event.title"] = "🎉 Event date: {0:dd/MM/yyyy}",
                    ["runtime.task.title"] = "Schedule: {0:dd/MM/yyyy}",
                    ["runtime.no_tasks"] = "There are no tasks for this day yet.",
                    ["runtime.saved"] = "✅ Saved!",
                    ["runtime.reminder.storm"] = "⚠️ {0}\nI SAID DO IT NOW!!!",
                    ["runtime.reminder.title"] = "⏰ Time to work!",
                    ["runtime.reminder.body"] = "Task: {0}\nClick here to stop the alarm!",
                    ["runtime.reminder.now"] = "✅ Do it now",
                    ["runtime.reminder.snooze"] = "⏳ Snooze 5 minutes",
                    ["runtime.timer.pomodoro_done.title"] = "🍅 Pomodoro complete!",
                    ["runtime.timer.pomodoro_done.body"] = "Great work! Take a break or continue for 5 more minutes?",
                    ["runtime.timer.break_done.title"] = "☕ Break complete!",
                    ["runtime.timer.break_done.body"] = "Break time is over. Let's get back to work!",
                    ["runtime.timer.more"] = "5 more minutes",
                    ["runtime.timer.break"] = "Take a break",
                    ["runtime.timer.work"] = "Work",
                    ["runtime.timer.status.work"] = "WORKING",
                    ["runtime.timer.status.break"] = "BREAK",
                    ["runtime.timer.status.paused"] = "PAUSED"
                },
                Personas = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Tsundere"] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["guidance.context.try"] = "Try right-clicking me. I-it's not like I'm waiting or anything.",
                        ["guidance.context.praise"] = "Hmph. You found it faster than I expected.",
                    ["guidance.context.details"] = "That menu opens Dashboard, Big Chat, Settings, Wardrobe, and Smol Astra. Don't forget it again, okay?",
                        ["settings.ai.subtitle"] = "Provider and model are my core. Choose carefully; I-it would be troublesome if you picked the wrong one.",
                        ["settings.ai.api_hint"] = "Each provider has its own key. I keep them in the right place, not because I'm worried about you or anything.",
                        ["settings.persona.label"] = "Choose one... I'm not nervous:",
                        ["help.dashboard.calendar"] = "Hmph. Click a day to add tasks or events. The dots show existing plans; the month title jumps dates, and the tomato starts Pomodoro. I made it obvious enough for you.",
                        ["help.dashboard.tasks"] = "Hmph. Tasks dated for this week appear here. Today and tomorrow are urgent; the rest stay in Upcoming, so don't pretend you couldn't find them.",
                        ["help.dashboard.canvas"] = "Hmph... Canvas is for brainstorming, sketching connections, and making an idea visible. It isn't just there to look cute.",
                        ["help.notes"] = "Hmph. Notes hold quick scraps of information. Press + to make one, or drag a card onto the desktop. I won't organize every thought for you... unless you ask properly.",
                        ["settings.system.subtitle"] = "Restoring settings only puts Astra back into a stable orbit. Starting over makes me forget everything... so remember me, okay?",
                        ["settings.save.button"] = "SAVE IT...",
                        ["guidance.calendar.try_today"] = "Try clicking today's cell. It's obvious... but I'll wait.",
                        ["guidance.calendar.try_tomato"] = "There's a tomato on my lap. Go on, click it. I put it there for a reason.",
                        ["guidance.pomodoro.details"] = "The working Astra, timer, and checklist stay together during focus. I made it tidy for you, that's all."
                    }
                }
            };
        }

        private static AstraLanguageFile CreateVietnameseDefaults()
        {
            return new AstraLanguageFile
            {
                Code = "vi",
                Name = "Vietnamese",
                Literals = BuildDefaultLiterals("vi"),
                Strings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["settings.appearance.enable_wardrobe"] = "Bật thay quần áo cho Astra",
                    ["runtime.smol.hit.ow"] = "Á!",
                    ["runtime.smol.hit.ouch"] = "Ui da!",
                    ["runtime.smol.hit.hurts"] = "Đau tớ!",
                    ["runtime.smol.hit.help"] = "Cứu!",
                    ["wardrobe.disabled.title"] = "Tủ đồ đang tắt",
                    ["wardrobe.disabled.body"] = "Hãy bật tùy chọn cho phép thay quần áo Astra trong cài đặt Giao diện trước.",
                    ["settings.appearance.title"] = "Giao diện",
                    ["settings.appearance.subtitle"] = "Chọn bố cục, ngôn ngữ và các tùy chọn thử phần làm quen.",
                    ["settings.appearance.dashboard"] = "Dashboard",
                    ["settings.appearance.wardrobe"] = "Tủ đồ",
                    ["settings.appearance.settings"] = "Cài đặt",
                    ["settings.appearance.language"] = "Ngôn ngữ",
                    ["settings.appearance.language_hint"] = "Các tệp ngôn ngữ nằm trong AppData. Bạn có thể sửa trực tiếp hoặc thêm một tệp JSON mới.",
                    ["settings.appearance.open_language_folder"] = "Mở thư mục ngôn ngữ",
                    ["settings.appearance.reload_languages"] = "Tải lại ngôn ngữ",
                    ["settings.appearance.onboarding"] = "Trạng thái phần làm quen",
                    ["settings.appearance.onboarding_hint"] = "Được lưu bằng HasCompletedOnboarding trong astra_database.json.",
                    ["settings.appearance.onboarding_done"] = "Trạng thái hiện tại: đã hoàn thành",
                    ["settings.appearance.onboarding_not_done"] = "Trạng thái hiện tại: chưa hoàn thành",
                    ["settings.appearance.preview_onboarding"] = "Xem thử phần làm quen",
                    ["settings.appearance.replay_next_launch"] = "Chạy lại ở lần mở sau",
                    ["settings.save.title"] = "Đã lưu cài đặt",
                    ["settings.save.body"] = "Astra đã lưu các cài đặt mới.",
                    ["settings.ai.title"] = "Cài đặt AI",
                    ["settings.ai.subtitle"] = "Nhà cung cấp và mô hình tạo nên lõi của Astra. Hãy chọn đúng để Astra trả lời ổn định.",
                    ["settings.ai.provider"] = "Nhà cung cấp",
                    ["settings.ai.model"] = "Mô hình",
                    ["settings.ai.custom_model"] = "Mô hình tùy chỉnh",
                    ["settings.ai.api_key"] = "Khóa API",
                    ["settings.ai.api_hint"] = "Mỗi nhà cung cấp có khóa API riêng, kể cả khi bạn chuyển đi rồi quay lại.",
                    ["settings.persona.title"] = "Tính cách và giọng nói",
                    ["settings.persona.label"] = "Tính cách có sẵn:",
                    ["settings.persona.system_prompt"] = "Lời nhắc hệ thống hiện tại:",
                    ["settings.system.title"] = "Hệ thống và dữ liệu",
                    ["settings.system.subtitle"] = "Khôi phục cài đặt để sửa lỗi nhanh, hoặc gặp lại Astra từ đầu với hồ sơ cục bộ mới.",
                    ["settings.save.button"] = "LƯU CÀI ĐẶT",
                    ["settings.current"] = "HIỆN TẠI: {0}",
                    ["settings.ai.custom_hint"] = "Chọn Tùy chỉnh để nhập mã mô hình bên dưới. Để trống nếu muốn dùng đề xuất của Astra.",
                    ["settings.cloud.signed_in_as"] = "Đã đăng nhập với {0}",
                    ["settings.cloud.last_sync"] = "Đồng bộ lần cuối: {0:g}",
                    ["settings.cloud.working"] = "Đang làm việc với Supabase...",
                    ["onboarding.brand.astra"] = "Astra",
                    ["onboarding.brand.cosmeris"] = "Cosmeris",
                    ["onboarding.click_astra"] = "Nhấn vào Astra để tiếp tục",
                    ["onboarding.close"] = "Đóng phần làm quen",
                    ["onboarding.page.1.title"] = "Xin chào",
                    ["onboarding.page.1.body"] = "Astra đây, người bạn mới của cậu!",
                    ["onboarding.page.2.title"] = "Trước tiên...",
                    ["onboarding.page.2.body"] = "Tớ có thể hỏi chúng ta nên dùng ngôn ngữ nào để trò chuyện không?",
                    ["onboarding.language.english"] = "Tiếng Anh",
                    ["onboarding.language.vietnamese"] = "Tiếng Việt",
                    ["onboarding.page.3.title"] = "Hiểu rồi!",
                    ["onboarding.page.3.body"] = "May thật đấy. Chúng ta đã nói cùng một ngôn ngữ rồi!",
                    ["onboarding.page.4.title"] = "Để tớ tự giới thiệu nhé!",
                    ["onboarding.page.4.body"] = "Tớ là Astra Cosmeris. Tớ sinh ra từ phía bên kia những vì sao, nhưng cậu cứ gọi tớ là Astra thôi.",
                    ["onboarding.page.5.title"] = "Tớ có thể giúp ngày của cậu nhẹ hơn.",
                    ["onboarding.page.5.body"] = "Tớ có thể trò chuyện, ghi nhớ ghi chú, theo dõi kế hoạch và nhắc cậu về những điều quan trọng một cách thật dịu dàng.",
                    ["onboarding.page.6.title"] = "Chúng ta sẽ cùng học hỏi.",
                    ["onboarding.page.6.body"] = "Tớ không phải lúc nào cũng hoàn hảo, nhưng tớ có thể thích nghi với cách cậu làm việc. Càng đồng hành lâu, tớ càng hiểu cách hỗ trợ cậu tốt hơn.",
                    ["onboarding.page.7.title"] = "Còn một điều nữa...",
                    ["onboarding.page.7.body"] = "Tớ vẫn chưa biết tên cậu. Astra nên gọi cậu là gì?",
                    ["onboarding.name.placeholder"] = "Nhập tên của cậu",
                    ["onboarding.page.8.title"] = "Cậu có muốn thiết lập phần lõi của tớ không?",
                    ["onboarding.page.8.body"] = "Một thiết lập AI nhỏ sẽ quyết định cách tớ suy nghĩ và trả lời. Cậu có thể làm ngay hoặc để sau cũng được.",
                    ["onboarding.choice.yes"] = "Đồng ý",
                    ["onboarding.choice.later"] = "Để sau",
                    ["onboarding.page.9.yes.title"] = "Cảm ơn cậu!",
                    ["onboarding.page.9.yes.body"] = "Tớ sẽ hướng dẫn cậu qua phần thiết lập nhanh. Chưa có gì được lưu cho đến khi chúng ta hoàn tất.",
                    ["onboarding.page.9.later.title"] = "Không sao đâu!",
                    ["onboarding.page.9.later.body"] = "Chúng ta có thể thiết lập AI sau trong Cài đặt. Astra vẫn là một người bạn đồng hành trên màn hình dù chưa có AI.",
                    ["onboarding.page.10.title"] = "Cùng tinh chỉnh phần lõi nhé.",
                    ["onboarding.ai.provider"] = "Nhà cung cấp",
                    ["onboarding.ai.model"] = "Mô hình",
                    ["onboarding.ai.api_key"] = "Khóa API",
                    ["onboarding.ai.api_placeholder"] = "Dán khóa API, hoặc để trống và thiết lập sau",
                    ["onboarding.page.11.title"] = "Xong rồi!",
                    ["onboarding.page.11.body"] = "Thỏa thuận nhỏ đầu tiên của chúng ta đã hoàn tất. Mình bắt đầu hành trình cùng nhau nhé?",
                    ["onboarding.validation.name.title"] = "Chỉ còn một điều nhỏ thôi",
                    ["onboarding.validation.name.body"] = "Hãy cho Astra biết nên gọi cậu là gì trước nhé.",
                    ["onboarding.validation.choice.title"] = "Chọn điều cậu thấy phù hợp",
                    ["onboarding.validation.choice.body"] = "Chọn Đồng ý hoặc Để sau, rồi nhấn vào Astra.",
                    ["onboarding.presentation.click_astra"] = "Nhấn vào Astra để tiếp tục",
                    ["onboarding.presentation.page.1.title"] = "Xin chào",
                    ["onboarding.presentation.page.1.body"] = "Astra đây, người bạn mới của cậu!",
                    ["onboarding.presentation.page.2.title"] = "Trước tiên...",
                    ["onboarding.presentation.page.2.body"] = "Tớ có thể giao tiếp với cậu\nbằng ngôn ngữ nào nhỉ?",
                    ["onboarding.presentation.page.3.title"] = "Hiểu rồi!",
                    ["onboarding.presentation.page.3.body"] = "Thật may vì chúng ta\ncó thể dùng cùng một ngôn ngữ!",
                    ["onboarding.presentation.page.4.title"] = "Để tớ tự giới thiệu nhé!",
                    ["onboarding.presentation.page.4.body"] = "Tớ là Astra Cosmeris.\nTớ đến từ bên kia những vì sao;\ncậu cứ gọi tớ là Astra.",
                    ["onboarding.presentation.page.5.title"] = "",
                    ["onboarding.presentation.page.5.body"] = "Astra có thể giúp cậu trò chuyện,\nghi nhớ, theo dõi kế hoạch và nhắc\nnhững điều quan trọng trong ngày.",
                    ["onboarding.presentation.page.6.title"] = "",
                    ["onboarding.presentation.page.6.body"] = "Tớ chưa hoàn hảo, nhưng có thể\nthích nghi với cách cậu làm việc.\nCàng trò chuyện lâu, tớ càng hiểu\ncách đồng hành cùng cậu tốt hơn.",
                    ["onboarding.presentation.page.7.title"] = "",
                    ["onboarding.presentation.page.7.body"] = "Mình sẽ tìm hiểu nhau thêm sau nhé.\nNhưng tớ vẫn chưa biết tên cậu.\nTớ nên gọi cậu là gì?",
                    ["onboarding.presentation.page.8.title"] = "",
                    ["onboarding.presentation.page.8.body"] = "Cậu có muốn thiết lập phần lõi\ncủa tớ không? Nó quyết định cách\ntớ suy nghĩ và trả lời cậu.",
                    ["onboarding.presentation.page.9.yes.title"] = "",
                    ["onboarding.presentation.page.9.yes.body"] = "Cảm ơn cậu nhiều nhé!\nĐể tớ hướng dẫn phần thiết lập.",
                    ["onboarding.presentation.page.9.later.title"] = "",
                    ["onboarding.presentation.page.9.later.body"] = "Không sao đâu. Mình có thể\nthiết lập sau trong Cài đặt Astra.",
                    ["onboarding.presentation.page.10.title"] = "",
                    ["onboarding.presentation.page.11.title"] = "",
                    ["onboarding.presentation.page.11.body"] = "Thỏa thuận đầu tiên của chúng ta\nđã hoàn tất. Mình bắt đầu\nhành trình cùng nhau nhé?",
                    ["guidance.help"] = "Trợ giúp",
                    ["guidance.discovered"] = "Được rồi. Astra sẽ nhớ rằng cậu đã tìm thấy chức năng này.",
                    ["guidance.context.try"] = "Thử nhấn chuột phải vào tớ xem.",
                    ["guidance.context.praise"] = "Hay lắm, cậu tìm thấy rồi!",
                    ["guidance.context.details"] = "Menu này là lối nhanh nhất để mở Dashboard, Big Chat, Cài đặt, Tủ đồ và Smol Astra.",
                    ["guidance.calendar.try_today"] = "Thử nhấn vào ô ngày hôm nay trong lịch nhé.",
                    ["guidance.calendar.praise_today"] = "Hoàn hảo. Mỗi ngày có thể chứa công việc và sự kiện; những chấm nhỏ cho cậu biết ngày đó đã có kế hoạch gì.",
                    ["guidance.calendar.try_tomato"] = "Giờ hãy tìm một quả cà chua trên đùi tớ rồi thử nhấn vào nó.",
                    ["guidance.calendar.praise_tomato"] = "Cậu đã tìm thấy Pomodoro. Quả cà chua trong Dashboard là đường nhanh nhất để trở lại phần thiết lập tập trung.",
                    ["guidance.pomodoro.try_start"] = "Chọn thời gian tập trung và nghỉ, rồi thử bắt đầu phiên nhé.",
                    ["guidance.pomodoro.details"] = "Trong một phiên, Astra đang làm việc, đồng hồ cà chua và danh sách việc sẽ ở cùng nhau để màn hình của cậu luôn gọn gàng.",
                    ["help.big_chat"] = "Big Chat giữ các cuộc trò chuyện dài, nhiều luồng chat, người quen, hình ảnh và nền chat ở cùng một nơi. Nhấn Enter để gửi, Ctrl+Enter để xuống dòng.",
                    ["help.dashboard.calendar"] = "Nhấn vào một ngày để thêm công việc hoặc sự kiện. Kế hoạch hiện có được đánh dấu bằng chấm; nhấn tháng và năm để đi nhanh, hoặc chọn quả cà chua để bắt đầu Pomodoro.",
                    ["help.dashboard.tasks"] = "Các công việc có ngày trong tuần này sẽ xuất hiện tại đây. Hôm nay và ngày mai được xem là khẩn cấp, những ngày còn lại nằm trong phần Sắp tới.",
                    ["help.dashboard.canvas"] = "Canvas là không gian tự do để động não, phác họa mối liên hệ và biến ý tưởng thành thứ cậu có thể nhìn thấy.",
                    ["help.notes"] = "Ghi chú dùng để lưu nhanh thông tin. Nhấn + để tạo, sửa trực tiếp, hoặc kéo thẻ ra khỏi Dashboard để nó nổi trên màn hình.",
                    ["help.pomodoro_setup"] = "Chọn thời gian tập trung và nghỉ, rồi bắt đầu. Astra sẽ mở tư thế làm việc, đồng hồ cà chua và checklist cùng nhau.",
                    ["help.settings.ai"] = "Chọn nhà cung cấp AI, mô hình và khóa API tại đây. Astra giữ khóa và mô hình riêng cho từng nhà cung cấp.",
                    ["help.settings.persona"] = "Chọn cách Astra trò chuyện hoặc sửa trực tiếp system prompt. Helpful là tính cách mặc định nhẹ nhàng và rõ ràng.",
                    ["help.settings.agent"] = "Quyền Agent quyết định Astra được phép làm hành động cục bộ nào và khi nào phải hỏi trước.",
                    ["help.settings.memory"] = "Xem và chỉnh sửa những điều Astra ghi nhớ tại đây. Xóa từng ký ức khi nó đã cũ hoặc không còn hữu ích.",
                    ["settings.memory.onboarding"] = "Đã hoàn tất onboarding",
                    ["settings.memory.tutorial"] = "Đã hoàn tất hướng dẫn",
                    ["settings.memory.name"] = "Tên người dùng",
                    ["settings.memory.user"] = "Ký ức người dùng",
                    ["settings.memory.auto"] = "Tự động ghi nhớ",
                    ["settings.memory.onboarding.detail"] = "Xóa ký ức này để hiện onboarding vào lần khởi động tiếp theo.",
                    ["settings.memory.tutorial.detail"] = "Xóa ký ức này để đặt lại toàn bộ hướng dẫn theo ngữ cảnh.",
                    ["help.settings.notifications"] = "Điều chỉnh âm thanh, thời lượng thông báo và cách nhắc theo lịch tại đây.",
                    ["help.settings.smol"] = "Preset vật lý cập nhật đồng thời các thanh chuyển động của Smol Astra; sau đó cậu vẫn có thể tinh chỉnh từng giá trị.",
                    ["help.settings.system"] = "Các thao tác hệ thống có thể dọn chat, khôi phục cài đặt hoặc chạy lại thiết lập ban đầu. Lựa chọn phá hủy dữ liệu luôn yêu cầu xác nhận.",
                    ["help.settings.appearance"] = "Chọn giao diện Dashboard, Tủ đồ, Cài đặt và ngôn ngữ UI. Nhấn lưu để áp dụng.",
                    ["help.settings.cloud"] = "Đăng nhập tại đây để đồng bộ công việc, sự kiện, ghi chú, thống kê sử dụng và lịch sử Pomodoro được hỗ trợ với AstraLite.",
                    ["calendar.jump.title"] = "Đi nhanh đến một tháng",
                    ["calendar.jump.month"] = "Tháng",
                    ["calendar.jump.year"] = "Năm",
                    ["calendar.jump.today"] = "Hôm nay",
                    ["calendar.jump.cancel"] = "Hủy",
                    ["calendar.jump.go"] = "Đi đến",
                    ["runtime.morning.title"] = "🎉 Chào buổi sáng!",
                    ["runtime.morning.body"] = "Hôm nay chúng ta có:\n{0} nhé!",
                    ["runtime.chat.delete.body"] = "Xóa \"{0}\" khỏi lịch sử Big Chat?",
                    ["runtime.event.delete.body"] = "Xóa '{0}' khỏi lịch? Nếu đây là sự kiện lặp, cả chuỗi cũng sẽ biến mất.",
                    ["runtime.pomodoro.start.body"] = "Bắt đầu Pomodoro với {0} tập trung và {1} phút nghỉ nhé?",
                    ["runtime.date.title"] = "📅 Ngày {0:dd/MM/yyyy}",
                    ["runtime.event.title"] = "🎉 Sự kiện ngày: {0:dd/MM/yyyy}",
                    ["runtime.task.title"] = "Lịch trình: {0:dd/MM/yyyy}",
                    ["runtime.no_tasks"] = "Cậu chưa có công việc nào trong ngày này cả~",
                    ["runtime.saved"] = "✅ Đã lưu!",
                    ["runtime.reminder.storm"] = "⚠️ {0}\nĐÃ BẢO LÀ LÀM NGAY ĐI CƠ MÀ!!!",
                    ["runtime.reminder.title"] = "⏰ Tới giờ làm việc!",
                    ["runtime.reminder.body"] = "Nhiệm vụ: {0}\nBấm vào đây để tắt báo động!",
                    ["runtime.reminder.now"] = "✅ Làm ngay",
                    ["runtime.reminder.snooze"] = "⏳ Lùi 5 phút",
                    ["runtime.timer.pomodoro_done.title"] = "🍅 Hết Pomodoro!",
                    ["runtime.timer.pomodoro_done.body"] = "Cậu đã làm rất tốt! Muốn nghỉ ngơi hay làm thêm 5 phút?",
                    ["runtime.timer.break_done.title"] = "☕ Hết giờ nghỉ!",
                    ["runtime.timer.break_done.body"] = "Hết giờ xả hơi rồi! Vào làm việc tiếp thôi!",
                    ["runtime.timer.more"] = "Cố thêm 5p",
                    ["runtime.timer.break"] = "Nghỉ ngơi",
                    ["runtime.timer.work"] = "Làm việc",
                    ["runtime.timer.status.work"] = "LÀM VIỆC",
                    ["runtime.timer.status.break"] = "NGHỈ NGƠI",
                    ["runtime.timer.status.paused"] = "TẠM DỪNG"
                },
                Personas = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Tsundere"] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["guidance.context.try"] = "Thử nhấn chuột phải vào tớ đi. K-không phải tớ đang chờ đâu nhé.",
                        ["guidance.context.praise"] = "Hmph. Cậu tìm ra nhanh hơn tớ nghĩ đấy.",
                        ["guidance.context.details"] = "Menu đó mở Dashboard, Big Chat, Cài đặt, Tủ đồ và Smol Astra. Lần sau đừng quên nữa, nghe chưa?",
                        ["settings.ai.subtitle"] = "Nhà cung cấp và mô hình là lõi sao của tớ. Chọn cẩn thận đi; n-nếu sai thì phiền lắm.",
                        ["settings.ai.api_hint"] = "Mỗi nhà cung cấp có khóa riêng. Tớ giữ đúng chỗ, không phải vì lo cho cậu hay gì đâu.",
                        ["settings.persona.label"] = "Chọn đi... tớ không hồi hộp đâu:",
                        ["help.dashboard.calendar"] = "Hmph. Nhấn một ngày để thêm công việc hoặc sự kiện. Các chấm là kế hoạch đã có; tiêu đề tháng dùng để nhảy ngày, còn quả cà chua mở Pomodoro. Tớ làm rõ vậy rồi đó.",
                        ["help.dashboard.tasks"] = "Hmph. Công việc trong tuần sẽ xuất hiện ở đây. Hôm nay và ngày mai là khẩn cấp, còn lại nằm trong phần Sắp tới, nên đừng giả vờ không tìm thấy nhé.",
                        ["help.dashboard.canvas"] = "Hmph... Canvas dùng để động não, phác họa liên kết và biến ý tưởng thành thứ nhìn thấy được. Không phải chỉ để trông dễ thương đâu.",
                        ["help.notes"] = "Hmph. Ghi chú giữ những mẩu thông tin nhanh. Nhấn + để tạo hoặc kéo thẻ ra màn hình. Tớ không sắp xếp mọi suy nghĩ cho cậu đâu... trừ khi cậu hỏi tử tế.",
                        ["settings.system.subtitle"] = "Khôi phục cài đặt chỉ đưa Astra về quỹ đạo ổn định. Gặp lại từ đầu thì tớ sẽ quên mọi thứ... cậu nhớ tớ nhé?",
                        ["settings.save.button"] = "LƯU ĐI...",
                        ["guidance.calendar.try_today"] = "Thử nhấn vào ô hôm nay đi. Rõ ràng thế mà... nhưng tớ sẽ chờ.",
                        ["guidance.calendar.try_tomato"] = "Có một quả cà chua trên đùi tớ. Nhấn vào đi, tớ đặt nó ở đó là có lý do đấy.",
                        ["guidance.pomodoro.details"] = "Astra đang làm việc, đồng hồ và danh sách sẽ ở cùng nhau trong lúc tập trung. Tớ sắp xếp gọn cho cậu thôi, không có gì đặc biệt cả."
                    }
                }
            };
        }
    }
}
