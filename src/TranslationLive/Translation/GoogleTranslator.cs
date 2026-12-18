using System.Net.Http.Json;
using System.Text.Json;
using TranslationLive.Speech;

namespace TranslationLive.Translation;

public sealed class GoogleTranslator(HttpClient http, Settings settings) : ITranslator
{
    public string Name => "Google";

    public async Task<string> TranslateAsync(IReadOnlyList<string> heard, IReadOnlyList<Exchange> earlier, Profile profile,
        SpokenLanguage language, CancellationToken stop)
    {
        string key = settings.Translation.GoogleKey;
        if (key.Length == 0)
            throw new UserError("Google needs a key: set Translation:GoogleKey in appsettings.Local.json.");

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://translation.googleapis.com/language/translate/v2");
        request.Headers.Add("X-goog-api-key", key);
        request.Content = JsonContent.Create(new { q = heard[0], target = "en", format = "text" });

        using HttpResponseMessage response = await http.SendAsync(request, stop);
        if (!response.IsSuccessStatusCode)
            throw new UserError($"Google refused the request: {(int)response.StatusCode} {response.ReasonPhrase}");
        using JsonDocument reply = JsonDocument.Parse(await response.Content.ReadAsStringAsync(stop));
        return reply.RootElement.GetProperty("data").GetProperty("translations")[0].GetProperty("translatedText").GetString() ?? "";
    }
}
