using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace AstraCosmeris_
{
    public class AstraCloudAuthSession
    {
        public string AccessToken { get; set; } = "";
        public string RefreshToken { get; set; } = "";
        public string UserId { get; set; } = "";
        public string Email { get; set; } = "";
        public DateTime? ExpiresAt { get; set; }
    }

    public class AstraCloudClient
    {
        private static readonly HttpClient Http = new();
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        private readonly string supabaseUrl;
        private readonly string anonKey;
        private readonly string accessToken;

        public AstraCloudClient(string supabaseUrl, string anonKey, string accessToken = "")
        {
            this.supabaseUrl = NormalizeSupabaseUrl(supabaseUrl);
            this.anonKey = anonKey?.Trim() ?? "";
            this.accessToken = accessToken?.Trim() ?? "";
        }

        public async Task<AstraCloudAuthSession> SignInAsync(string email, string password)
        {
            return await AuthenticateAsync("token?grant_type=password", email, password);
        }

        public async Task<AstraCloudAuthSession> SignUpAsync(string email, string password)
        {
            return await AuthenticateAsync("signup", email, password);
        }

        public async Task<AstraCloudAuthSession> RefreshAsync(string refreshToken)
        {
            var request = CreateRequest(HttpMethod.Post, $"{supabaseUrl}/auth/v1/token?grant_type=refresh_token", useAccessToken: false);
            request.Content = JsonContent(new { refresh_token = refreshToken });

            var response = await SendAsync<AuthResponse>(request)
                ?? throw new InvalidOperationException("Supabase did not return an auth response.");
            return ToAuthSession(response);
        }

        public async Task<List<T>> GetRowsAsync<T>(string table, string query)
        {
            var request = CreateRequest(HttpMethod.Get, $"{supabaseUrl}/rest/v1/{table}?{query}", useAccessToken: true);
            return await SendAsync<List<T>>(request) ?? new List<T>();
        }

        public async Task UpsertRowsAsync<T>(string table, IEnumerable<T> rows)
        {
            var request = CreateRequest(HttpMethod.Post, $"{supabaseUrl}/rest/v1/{table}?on_conflict=id", useAccessToken: true);
            request.Headers.TryAddWithoutValidation("Prefer", "resolution=merge-duplicates,return=minimal");
            request.Content = JsonContent(rows);
            await SendAsync<object>(request);
        }

        public async Task PatchRowAsync(string table, string id, Dictionary<string, object?> values)
        {
            var request = CreateRequest(
                HttpMethod.Patch,
                $"{supabaseUrl}/rest/v1/{table}?id=eq.{Uri.EscapeDataString(id)}",
                useAccessToken: true);
            request.Headers.TryAddWithoutValidation("Prefer", "return=minimal");
            request.Content = JsonContent(values);
            await SendAsync<object>(request);
        }

        private async Task<AstraCloudAuthSession> AuthenticateAsync(string endpoint, string email, string password)
        {
            var request = CreateRequest(HttpMethod.Post, $"{supabaseUrl}/auth/v1/{endpoint}", useAccessToken: false);
            request.Content = JsonContent(new { email, password });

            var response = await SendAsync<AuthResponse>(request)
                ?? throw new InvalidOperationException("Supabase did not return an auth response.");
            return ToAuthSession(response);
        }

        private HttpRequestMessage CreateRequest(HttpMethod method, string url, bool useAccessToken)
        {
            if (string.IsNullOrWhiteSpace(supabaseUrl))
                throw new InvalidOperationException("Supabase URL is required.");
            if (string.IsNullOrWhiteSpace(anonKey))
                throw new InvalidOperationException("Supabase anon key is required.");
            if (useAccessToken && string.IsNullOrWhiteSpace(accessToken))
                throw new InvalidOperationException("Please sign in before syncing.");

            var request = new HttpRequestMessage(method, url);
            request.Headers.TryAddWithoutValidation("apikey", anonKey);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", useAccessToken ? accessToken : anonKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            return request;
        }

        private static StringContent JsonContent<T>(T value) =>
            new(JsonSerializer.Serialize(value, JsonOptions), Encoding.UTF8, "application/json");

        private static async Task<T?> SendAsync<T>(HttpRequestMessage request)
        {
            using HttpResponseMessage response = await Http.SendAsync(request);
            string text = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                string message = TryGetSupabaseError(text);
                throw new InvalidOperationException(message);
            }

            if (string.IsNullOrWhiteSpace(text))
                return default;

            return JsonSerializer.Deserialize<T>(text, JsonOptions);
        }

        private static string TryGetSupabaseError(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return "Supabase request failed.";

            try
            {
                using JsonDocument doc = JsonDocument.Parse(text);
                JsonElement root = doc.RootElement;
                foreach (string key in new[] { "msg", "message", "error_description", "hint", "error" })
                {
                    if (root.TryGetProperty(key, out JsonElement value) && value.ValueKind == JsonValueKind.String)
                        return value.GetString() ?? "Supabase request failed.";
                }
            }
            catch
            {
            }

            return text.Length > 240 ? text[..240] : text;
        }

        private static AstraCloudAuthSession ToAuthSession(AuthResponse response)
        {
            AuthUserResponse? user = response.User ?? response.Session?.User;
            string accessToken = response.AccessToken ?? response.Session?.AccessToken ?? "";
            string refreshToken = response.RefreshToken ?? response.Session?.RefreshToken ?? "";
            int expiresIn = response.ExpiresIn ?? response.Session?.ExpiresIn ?? 0;

            if (user == null || string.IsNullOrWhiteSpace(user.Id) || string.IsNullOrWhiteSpace(user.Email))
                throw new InvalidOperationException("Supabase did not return a user.");

            if (string.IsNullOrWhiteSpace(accessToken))
                throw new InvalidOperationException("Account created. Check Supabase email confirmation, then sign in.");

            return new AstraCloudAuthSession
            {
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                UserId = user.Id,
                Email = user.Email,
                ExpiresAt = expiresIn > 0 ? DateTime.UtcNow.AddSeconds(Math.Max(30, expiresIn - 60)) : null
            };
        }

        private static string NormalizeSupabaseUrl(string value)
        {
            string trimmed = (value ?? "").Trim();
            return trimmed.EndsWith("/") ? trimmed.TrimEnd('/') : trimmed;
        }

        private class AuthResponse
        {
            [JsonPropertyName("access_token")]
            public string? AccessToken { get; set; }

            [JsonPropertyName("refresh_token")]
            public string? RefreshToken { get; set; }

            [JsonPropertyName("expires_in")]
            public int? ExpiresIn { get; set; }

            [JsonPropertyName("user")]
            public AuthUserResponse? User { get; set; }

            [JsonPropertyName("session")]
            public AuthSessionResponse? Session { get; set; }
        }

        private class AuthSessionResponse
        {
            [JsonPropertyName("access_token")]
            public string? AccessToken { get; set; }

            [JsonPropertyName("refresh_token")]
            public string? RefreshToken { get; set; }

            [JsonPropertyName("expires_in")]
            public int? ExpiresIn { get; set; }

            [JsonPropertyName("user")]
            public AuthUserResponse? User { get; set; }
        }

        private class AuthUserResponse
        {
            [JsonPropertyName("id")]
            public string Id { get; set; } = "";

            [JsonPropertyName("email")]
            public string Email { get; set; } = "";
        }
    }
}
