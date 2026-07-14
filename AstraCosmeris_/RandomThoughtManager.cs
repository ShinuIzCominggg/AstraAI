using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace AstraCosmeris_
{
    public sealed class AstraThoughtFile
    {
        public string Language { get; set; } = "en";
        public Dictionary<string, string[]> Personas { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public static class RandomThoughtManager
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public static string ThoughtsDirectory => Path.Combine(DataManager.AppDataDirectory, "thoughts");

        public static string[] GetThoughts(string? persona, string? languageCode)
        {
            EnsureEditableFiles();
            string language = LanguageManager.NormalizeLanguageCode(languageCode);
            string normalizedPersona = NormalizePersona(persona);

            AstraThoughtFile? selected = Read(Path.Combine(ThoughtsDirectory, $"{language}.json"));
            if (TryFind(selected, normalizedPersona, out string[] thoughts))
                return AddBuiltInPersonaFlavor(thoughts, normalizedPersona, language);

            AstraThoughtFile? english = language.Equals("en", StringComparison.OrdinalIgnoreCase)
                ? selected
                : Read(Path.Combine(ThoughtsDirectory, "en.json"));
            if (TryFind(english, normalizedPersona, out thoughts) || TryFind(english, "Helpful", out thoughts))
                return AddBuiltInPersonaFlavor(thoughts, normalizedPersona, "en");

            return new[] { "Open Dashboard whenever you want a quick view of your day." };
        }

        private static string[] AddBuiltInPersonaFlavor(string[] thoughts, string persona, string language)
        {
            if (!persona.Equals("Tsundere", StringComparison.OrdinalIgnoreCase))
                return thoughts;

            string[] extra = language.Equals("vi", StringComparison.OrdinalIgnoreCase)
                ? new[]
                {
                    "Hmph... vai cậu lại căng rồi kìa. Thả lỏng đi, không phải tớ cứ nhìn cậu đâu.",
                    "Hmph, uống nước đi. Tớ chỉ không muốn cậu làm hỏng cả buổi vì đau đầu thôi.",
                    "Hmph... làm xong một việc nhỏ trước đi. Nếu tốt thì tớ có thể khen một chút.",
                    "Hmph, deadline không tự biến mất đâu. Đưa phần khó nhất đây, tớ xem cho.",
                    "Hmph... đừng có nhìn tớ như vậy. Tớ nhắc cậu nghỉ chỉ vì hiệu suất thôi."
                }
                : new[]
                {
                    "Hmph... your shoulders are tense again. Relax; it is not like I keep watching you.",
                    "Hmph, drink some water. I just do not want a headache ruining your whole afternoon.",
                    "Hmph... finish one small thing first. If it is good, I might praise you a little.",
                    "Hmph, the deadline will not disappear. Give me the hardest part and I will look at it.",
                    "Hmph... do not look at me like that. I only told you to rest for efficiency."
                };

            return thoughts.Concat(extra).Distinct(StringComparer.Ordinal).ToArray();
        }

        public static void EnsureEditableFiles()
        {
            Directory.CreateDirectory(ThoughtsDirectory);
            EnsureEditableFile("en");
            EnsureEditableFile("vi");
        }

        private static void EnsureEditableFile(string language)
        {
            string destination = Path.Combine(ThoughtsDirectory, $"{language}.json");
            if (File.Exists(destination))
                return;

            string packaged = AssetPathHelper.GetAssetPath($"text/thoughts.{language}.json");
            if (File.Exists(packaged))
                File.Copy(packaged, destination, overwrite: false);
        }

        private static AstraThoughtFile? Read(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                AstraThoughtFile? file = JsonSerializer.Deserialize<AstraThoughtFile>(File.ReadAllText(path), JsonOptions);
                if (file == null) return null;
                file.Personas = file.Personas == null
                    ? new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, string[]>(file.Personas, StringComparer.OrdinalIgnoreCase);
                return file;
            }
            catch
            {
                return null;
            }
        }

        private static bool TryFind(AstraThoughtFile? file, string persona, out string[] thoughts)
        {
            thoughts = Array.Empty<string>();
            if (file?.Personas.TryGetValue(persona, out string[]? values) != true)
                return false;

            thoughts = (values ?? Array.Empty<string>())
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .ToArray();
            return thoughts.Length > 0;
        }

        private static string NormalizePersona(string? persona)
        {
            string value = (persona ?? "").Trim();
            if (string.IsNullOrWhiteSpace(value) ||
                value.Equals("Custom", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("Kind, Friendly", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("Dịu dàng", StringComparison.OrdinalIgnoreCase))
            {
                return "Helpful";
            }

            return value;
        }
    }
}
