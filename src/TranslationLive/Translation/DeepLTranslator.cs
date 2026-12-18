using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using TranslationLive.Speech;

namespace TranslationLive.Translation;

public sealed class DeepLTranslator(HttpClient http, Settings settings) : ITranslator
{
    public string Name => "DeepL";

    public async Task<string> TranslateAsync(IReadOnlyList<string> heard, IReadOnlyList<Exchange> earlier, Profile profile,
        SpokenLanguage language, CancellationToken stop)
    {
        string key = settings.Translation.DeepLKey;
        if (key.Length == 0)
            throw new UserError("DeepL needs a key: set Translation:DeepLKey in appsettings.Local.json.");

        // Free keys end in ":fx" and only work on the free address.
        string host = key.EndsWith(":fx") ? "api-free.deepl.com" : "api.deepl.com";
        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://{host}/v2/translate");
        request.Headers.Authorization = new AuthenticationHeaderValue("DeepL-Auth-Key", key);
        request.Content = JsonContent.Create(new
        {
            text = new[] { heard[0] },
            target_lang = "EN-US",
            context = string.Join('\n', earlier.Select(e => e.Heard[0])),
        });

        using HttpResponseMessage response = await http.SendAsync(request, stop);
        if (!response.IsSuccessStatusCode)
            throw new UserError($"DeepL refused the request: {(int)response.StatusCode} {response.ReasonPhrase}");
        using JsonDocument reply = JsonDocument.Parse(await response.Content.ReadAsStringAsync(stop));
        return reply.RootElement.GetProperty("translations")[0].GetProperty("text").GetString() ?? "";
    }
}
