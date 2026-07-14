using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace AstraCosmeris_
{
    public static class AstraBrain
    {
        private static readonly HttpClient _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(120) };
        private static readonly Regex MarkdownImageRegex = new(@"!\[(?<alt>[^\]]*)\]\((?<path>[^)]+)\)", RegexOptions.Compiled);
        private const long MaxImageAttachmentBytes = 15L * 1024L * 1024L;

        public static bool CanUseCloudBrain()
        {
            var data = DataManager.Data;
            return data.ApiProvider == "Ollama" || !string.IsNullOrWhiteSpace(data.ApiKey);
        }

        public static async Task<string> ThinkAndReply(string? oneShotUserPrompt = null, string? additionalSystemContext = null)
        {
            DataManager.NormalizeData();
            var data = DataManager.Data;
            string apiKey = data.ApiKey;
            string provider = data.ApiProvider;
            string targetModel = string.IsNullOrWhiteSpace(data.ApiModel)
                ? DataManager.GetDefaultModelForProvider(provider)
                : data.ApiModel.Trim();

            // Use the complete persisted active thread so closing and reopening Astra does not
            // discard conversational context. DataManager still bounds a thread to 1,000 messages.
            var modelHistory = string.IsNullOrWhiteSpace(oneShotUserPrompt)
                ? BuildHistoryItems(DataManager.GetModelHistory())
                : BuildHistoryItems(new[]
                {
                    new Dictionary<string, string>
                    {
                        ["role"] = "user",
                        ["content"] = oneShotUserPrompt
                    }
                });
            string factsJson = JsonSerializer.Serialize(data.Facts);
            string responseLanguage = BuildResponseLanguageInstruction(modelHistory);
            string extraContext = string.IsNullOrWhiteSpace(additionalSystemContext) ? "" : $"\n\n{additionalSystemContext}";
            string systemContext = $"{data.SystemPrompt}\n\n{responseLanguage}\n\n{AstraLocalAgent.BuildToolSystemPrompt()}\n\n[USER FACTS/MEMORY]: {factsJson}{extraContext}";

            if (string.IsNullOrEmpty(apiKey) && provider != "Ollama")
                return "Cậu chưa nhập API Key trong phần Cài đặt kìa!";

            try
            {
                if (provider is "OpenAI" or "Groq" or "OpenRouter" or "Mistral" or "DeepSeek" or "xAI")
                {
                    string apiUrl = provider switch
                    {
                        "OpenAI" => "https://api.openai.com/v1/chat/completions",
                        "Groq" => "https://api.groq.com/openai/v1/chat/completions",
                        "OpenRouter" => "https://openrouter.ai/api/v1/chat/completions",
                        "Mistral" => "https://api.mistral.ai/v1/chat/completions",
                        "DeepSeek" => "https://api.deepseek.com/chat/completions",
                        "xAI" => "https://api.x.ai/v1/chat/completions",
                        _ => ""
                    };

                    bool includeImageParts = provider is "OpenAI" or "OpenRouter" or "xAI" ||
                                             (provider == "Groq" && IsLikelyVisionModel(targetModel));
                    var messagesList = new List<object> { new { role = "system", content = systemContext } };
                    foreach (var msg in modelHistory)
                    {
                        if (includeImageParts)
                            AddOpenAiCompatibleMessage(messagesList, msg);
                        else
                            messagesList.Add(new { role = msg.Role, content = BuildTextOnlyContent(msg) });
                    }

                    var requestData = new { model = targetModel, messages = messagesList };
                    var content = new StringContent(JsonSerializer.Serialize(requestData), Encoding.UTF8, "application/json");
                    using var request = new HttpRequestMessage(HttpMethod.Post, apiUrl) { Content = content };
                    request.Headers.Add("Authorization", $"Bearer {apiKey}");

                    HttpResponseMessage response = await _httpClient.SendAsync(request);
                    response.EnsureSuccessStatusCode();

                    JsonNode? jsonNode = JsonNode.Parse(await response.Content.ReadAsStringAsync());
                    return jsonNode?["choices"]?[0]?["message"]?["content"]?.ToString() ?? ProviderResponseError(provider);
                }

                if (provider == "Gemini")
                {
                    string safeModel = Uri.EscapeDataString(targetModel);
                    string apiUrl = $"https://generativelanguage.googleapis.com/v1beta/models/{safeModel}:generateContent?key={Uri.EscapeDataString(apiKey)}";
                    var contentsList = new List<object>
                    {
                        new { role = "user", parts = new List<object> { new { text = $"[SYSTEM PROMPT & CONTEXT]: {systemContext}\n\n[USER]: Xin chào" } } },
                        new { role = "model", parts = new List<object> { new { text = "Vâng, tớ đã hiểu hoàn toàn thông tin hiện tại của cậu!" } } }
                    };

                    foreach (var msg in modelHistory)
                    {
                        string role = msg.Role == "user" ? "user" : "model";
                        contentsList.Add(new { role, parts = BuildGeminiParts(msg) });
                    }

                    var requestData = new { contents = contentsList };
                    var content = new StringContent(JsonSerializer.Serialize(requestData), Encoding.UTF8, "application/json");

                    HttpResponseMessage response = await _httpClient.PostAsync(apiUrl, content);
                    response.EnsureSuccessStatusCode();

                    JsonNode? jsonNode = JsonNode.Parse(await response.Content.ReadAsStringAsync());
                    return jsonNode?["candidates"]?[0]?["content"]?["parts"]?[0]?["text"]?.ToString() ?? ProviderResponseError(provider);
                }

                if (provider == "Claude")
                {
                    string apiUrl = "https://api.anthropic.com/v1/messages";
                    var messagesList = new List<object>();
                    foreach (var msg in modelHistory)
                        AddClaudeMessage(messagesList, msg);

                    var requestData = new { model = targetModel, max_tokens = 1024, system = systemContext, messages = messagesList };
                    var content = new StringContent(JsonSerializer.Serialize(requestData), Encoding.UTF8, "application/json");
                    using var request = new HttpRequestMessage(HttpMethod.Post, apiUrl) { Content = content };
                    request.Headers.Add("x-api-key", apiKey);
                    request.Headers.Add("anthropic-version", "2023-06-01");

                    HttpResponseMessage response = await _httpClient.SendAsync(request);
                    response.EnsureSuccessStatusCode();

                    JsonNode? jsonNode = JsonNode.Parse(await response.Content.ReadAsStringAsync());
                    return jsonNode?["content"]?[0]?["text"]?.ToString() ?? ProviderResponseError(provider);
                }

                if (provider == "Ollama")
                {
                    string apiUrl = "http://localhost:11434/api/chat";
                    var messagesList = new List<object> { new { role = "system", content = systemContext } };
                    foreach (var msg in modelHistory)
                    {
                        if (msg.Images.Count > 0 && msg.Role == "user" && IsLikelyVisionModel(targetModel))
                            messagesList.Add(new { role = msg.Role, content = msg.Text, images = msg.Images.Select(i => i.Base64).ToArray() });
                        else
                            messagesList.Add(new { role = msg.Role, content = BuildTextOnlyContent(msg) });
                    }

                    var requestData = new { model = targetModel, messages = messagesList, stream = false };
                    var content = new StringContent(JsonSerializer.Serialize(requestData), Encoding.UTF8, "application/json");

                    HttpResponseMessage response = await _httpClient.PostAsync(apiUrl, content);
                    response.EnsureSuccessStatusCode();

                    JsonNode? jsonNode = JsonNode.Parse(await response.Content.ReadAsStringAsync());
                    return jsonNode?["message"]?["content"]?.ToString() ?? ProviderResponseError(provider);
                }
            }
            catch (TaskCanceledException ex) when (!ex.CancellationToken.IsCancellationRequested)
            {
                return $"[{provider} ({targetModel})] The request timed out after 120 seconds. Please try again or choose a faster model.";
            }
            catch (Exception ex)
            {
                string errorLabel = IsVietnamese() ? "Lỗi" : "Error";
                return $"[{errorLabel} {provider} ({targetModel})] {MaskSecret(ex.Message, apiKey)}";
            }

            return IsVietnamese()
                ? "Nhà cung cấp này chưa được hỗ trợ."
                : "This provider is not supported.";
        }

        private static bool IsVietnamese() =>
            LanguageManager.NormalizeLanguageCode(DataManager.Data.UiConfig.LanguageCode)
                .Equals("vi", StringComparison.OrdinalIgnoreCase);

        private static string BuildResponseLanguageInstruction(IReadOnlyList<ChatHistoryItem> history)
        {
            string latestUserMessage = history.LastOrDefault(item => item.Role == "user")?.Text ?? "";
            string? requestedLanguage = history
                .Where(item => item.Role == "user")
                .Reverse()
                .Select(item => GetExplicitRequestedLanguage(item.Text))
                .FirstOrDefault(language => !string.IsNullOrWhiteSpace(language));
            if (!string.IsNullOrWhiteSpace(requestedLanguage))
                return $"The user explicitly requested {requestedLanguage}. Reply in {requestedLanguage} until they request another language.";

            return string.IsNullOrWhiteSpace(latestUserMessage)
                ? (IsVietnamese() ? "Reply in Vietnamese." : "Reply in English.")
                : "Reply in the same language as the latest user message. If the user explicitly asks for another language, use that requested language instead.";
        }

        private static string? GetExplicitRequestedLanguage(string text)
        {
            Match match = Regex.Match(
                text ?? "",
                @"\b(?:reply|respond|answer|speak|write|talk|use)\s+(?:to\s+me\s+)?(?:in|using)?\s*(English|Vietnamese|French|Spanish|German|Italian|Portuguese|Japanese|Korean|Chinese|Thai|Russian|Indonesian)\b",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return match.Success ? match.Groups[1].Value : null;
        }

        private static string ProviderResponseError(string provider) => IsVietnamese()
            ? $"Không thể đọc phản hồi từ {provider}."
            : $"Could not read the response from {provider}.";

        private static List<ChatHistoryItem> BuildHistoryItems(IEnumerable<Dictionary<string, string>> messages)
        {
            return messages.Select(BuildHistoryItem).ToList();
        }

        private static ChatHistoryItem BuildHistoryItem(Dictionary<string, string> message)
        {
            message.TryGetValue("role", out string? role);
            message.TryGetValue("content", out string? content);

            var images = new List<ImageAttachment>();
            string text = MarkdownImageRegex.Replace(content ?? "", match =>
            {
                string path = NormalizeAttachmentPath(match.Groups["path"].Value);
                string alt = match.Groups["alt"].Value;
                if (TryLoadImageAttachment(path, alt, out ImageAttachment? image) && image != null)
                {
                    images.Add(image);
                    return $"[Attached image: {Path.GetFileName(image.Path)}]";
                }

                return match.Value;
            }).Trim();

            if (string.IsNullOrWhiteSpace(text) && images.Count > 0)
                text = "Please inspect the attached image.";

            return new ChatHistoryItem(NormalizeRole(role), text, images);
        }

        private static void AddOpenAiCompatibleMessage(List<object> messages, ChatHistoryItem item)
        {
            if (item.Images.Count == 0 || item.Role != "user")
            {
                messages.Add(new { role = item.Role, content = BuildTextOnlyContent(item) });
                return;
            }

            var parts = new List<object>
            {
                new { type = "text", text = string.IsNullOrWhiteSpace(item.Text) ? "Please inspect the attached image." : item.Text }
            };

            foreach (ImageAttachment image in item.Images)
            {
                parts.Add(new
                {
                    type = "image_url",
                    image_url = new { url = $"data:{image.MimeType};base64,{image.Base64}" }
                });
            }

            messages.Add(new { role = item.Role, content = parts });
        }

        private static List<object> BuildGeminiParts(ChatHistoryItem item)
        {
            var parts = new List<object>
            {
                new { text = string.IsNullOrWhiteSpace(item.Text) ? "Please inspect the attached image." : item.Text }
            };

            if (item.Role == "user")
            {
                foreach (ImageAttachment image in item.Images)
                {
                    parts.Add(new
                    {
                        inline_data = new
                        {
                            mime_type = image.MimeType,
                            data = image.Base64
                        }
                    });
                }
            }

            return parts;
        }

        private static void AddClaudeMessage(List<object> messages, ChatHistoryItem item)
        {
            if (item.Images.Count == 0 || item.Role != "user")
            {
                messages.Add(new { role = item.Role, content = BuildTextOnlyContent(item) });
                return;
            }

            var parts = new List<object>
            {
                new { type = "text", text = string.IsNullOrWhiteSpace(item.Text) ? "Please inspect the attached image." : item.Text }
            };

            foreach (ImageAttachment image in item.Images)
            {
                parts.Add(new
                {
                    type = "image",
                    source = new
                    {
                        type = "base64",
                        media_type = image.MimeType,
                        data = image.Base64
                    }
                });
            }

            messages.Add(new { role = item.Role, content = parts });
        }

        private static string BuildTextOnlyContent(ChatHistoryItem item)
        {
            if (item.Images.Count == 0)
                return item.Text;

            string names = string.Join(", ", item.Images.Select(i => Path.GetFileName(i.Path)));
            string note = $"[Attached image(s): {names}. This provider/model did not receive image pixels.]";
            return string.IsNullOrWhiteSpace(item.Text) ? note : $"{item.Text}\n\n{note}";
        }

        private static bool TryLoadImageAttachment(string path, string altText, out ImageAttachment? image)
        {
            image = null;
            try
            {
                string fullPath = Path.GetFullPath(path);
                if (!File.Exists(fullPath))
                    return false;

                var info = new FileInfo(fullPath);
                if (info.Length <= 0 || info.Length > MaxImageAttachmentBytes)
                    return false;

                if (!TryGetImageMimeType(info.Extension, out string mimeType))
                    return false;

                image = new ImageAttachment(altText, fullPath, mimeType, Convert.ToBase64String(File.ReadAllBytes(fullPath)));
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string NormalizeAttachmentPath(string path)
        {
            string clean = (path ?? "").Trim().Trim('"');
            if (Uri.TryCreate(clean, UriKind.Absolute, out Uri? uri) && uri.IsFile)
                return uri.LocalPath;

            return clean;
        }

        private static bool TryGetImageMimeType(string extension, out string mimeType)
        {
            mimeType = extension.ToLowerInvariant() switch
            {
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".webp" => "image/webp",
                ".gif" => "image/gif",
                _ => ""
            };

            return !string.IsNullOrWhiteSpace(mimeType);
        }

        private static string NormalizeRole(string? role)
        {
            return string.Equals(role, "user", StringComparison.OrdinalIgnoreCase) ? "user" : "assistant";
        }

        private static bool IsLikelyVisionModel(string model)
        {
            string normalized = (model ?? "").ToLowerInvariant();
            string[] markers =
            {
                "vision", "gpt-4o", "gpt-4.1", "gemini", "claude-3",
                "llama-4", "scout", "maverick", "pixtral", "qwen-vl", "qwen2-vl"
            };

            return markers.Any(normalized.Contains);
        }

        private static string MaskSecret(string message, string secret)
        {
            if (string.IsNullOrEmpty(secret)) return message;
            return message.Replace(secret, "[hidden]", StringComparison.Ordinal);
        }

        private sealed record ChatHistoryItem(string Role, string Text, List<ImageAttachment> Images);

        private sealed record ImageAttachment(string AltText, string Path, string MimeType, string Base64);
    }
}
