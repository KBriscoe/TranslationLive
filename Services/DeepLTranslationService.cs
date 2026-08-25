using TranslationLive.Models;
using TranslationLive.Services.Interface;
using System.Text.Json;

namespace TranslationLive.Services
{
    public class DeepLTranslationService : ITranslationService
    {
        private readonly HttpClient _httpClient;
        private readonly string _apiKey;
        private const string DeepLApiUrl = "https://api-free.deepl.com/v2/translate";

        public DeepLTranslationService(HttpClient httpClient, IConfiguration configuration)
        {
            _httpClient = httpClient;
            _apiKey = configuration["DeepL:ApiKey"] ?? throw new ArgumentNullException("DeepL API key is not configured.");
        }

        public async Task<string> TranslateAsync(string text, Language targetLanguage)
        {
            string? targetLangCode = targetLanguage.ToString().Substring(0, 2).ToLower(); // Assuming Language enum matches DeepL codes

            FormUrlEncodedContent content = new(new[]
            {
                new KeyValuePair<string, string>("auth_key", _apiKey),
                new KeyValuePair<string, string>("text", text),
                new KeyValuePair<string, string>("target_lang", targetLangCode)
            });

            HttpResponseMessage response = await _httpClient.PostAsync(DeepLApiUrl, content);

            if (response.IsSuccessStatusCode)
            {
                string? jsonResponse = await response.Content.ReadAsStringAsync();
                using JsonDocument document = JsonDocument.Parse(jsonResponse);
                JsonElement root = document.RootElement;
                JsonElement translations = root.GetProperty("translations");
                string? translatedText = translations[0].GetProperty("text").GetString();
                return translatedText ?? string.Empty;
            }
            else
            {
                throw new Exception($"DeepL API call failed with status code {response.StatusCode}: {response.ReasonPhrase}");
            }
        }
    }
}
