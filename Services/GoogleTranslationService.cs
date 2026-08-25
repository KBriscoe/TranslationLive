using System.Text.Json;
using System.Web;
using TranslationLive.Models;
using TranslationLive.Services.Interface;

namespace TranslationLive.Services
{
    public class GoogleTranslationService : ITranslationService
    {
        private readonly HttpClient _httpClient;
        private const string GoogleTranslateApiUrl = "https://translation.googleapis.com/language/translate/v2";
        private readonly string _apiKey;

        public GoogleTranslationService(HttpClient httpClient, IConfiguration configuration)
        {
            _httpClient = httpClient;
            _apiKey = configuration["Google:ApiKey"] ?? throw new ArgumentNullException("Google API key is not configured.");
        }

        public async Task<string> TranslateAsync(string text, Language targetLanguage)
        {
            string targetLangCode = targetLanguage.ToString().Substring(0, 2).ToLower(); // Assuming Language enum matches Google codes

            var query = HttpUtility.ParseQueryString(string.Empty);
            query["q"] = text;
            query["target"] = targetLangCode;
            query["key"] = _apiKey;

            string requestUrl = $"{GoogleTranslateApiUrl}?{query}";

            HttpResponseMessage response = await _httpClient.GetAsync(requestUrl);

            if (response.IsSuccessStatusCode)
            {
                string jsonResponse = await response.Content.ReadAsStringAsync();
                using JsonDocument document = JsonDocument.Parse(jsonResponse);
                JsonElement root = document.RootElement;
                JsonElement translations = root.GetProperty("data").GetProperty("translations");
                string? translatedText = translations[0].GetProperty("translatedText").GetString();
                return translatedText ?? string.Empty;
            }
            else
            {
                throw new Exception($"Google Translate API call failed with status code {response.StatusCode}: {response.ReasonPhrase}");
            }
        }
    }
}
