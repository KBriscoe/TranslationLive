using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using TranslationLive.Speech;

namespace TranslationLive.Translation;

/// <summary>The model running in KoboldCpp on this machine. Nothing leaves it.</summary>
public sealed class LocalTranslator(Settings settings) : ITranslator
{
    // A new connection for every line. KoboldCpp closes each one about 50 ms after its reply, and a line sent on
    // it in that time is lost.
    private readonly HttpClient _http = new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.Zero })
    {
        Timeout = TimeSpan.FromSeconds(30),
    };

    private const string Instructions = """
        You write live English subtitles for streams and videos. Each message is the next thing said, as speech
        recognition heard it.

        - Write what a native English speaker would say in that situation, with the same attitude. Translate the
          meaning of the whole line, never word by word.
        - This is casual talk. Turn slang, swearing, fillers and idioms into the everyday English equivalent, going
          by the speaker's region and what they're doing. Words for addressing someone (Spanish "boludo", "loco" or
          "tío") are "dude", "man" or nothing at all, and swearing stays as strong as it was.
        - Speech recognition mishears. When two versions are given they are two attempts at the same speech: work out
          what was really said from both, from the earlier lines and from what makes sense, and give one translation.
        - A line can be cut off in the middle. Translate what is there; don't finish it.
        - When no sense can be made of a line, reply with only: -
        - If it's already English, repeat it unchanged.
        - Reply with the English only: no notes, no quotation marks, no alternatives. Don't repeat earlier lines.
        """;

    public string Name => "Local";

    public async Task<string> TranslateAsync(IReadOnlyList<string> heard, IReadOnlyList<Exchange> earlier, Profile profile,
        SpokenLanguage language, CancellationToken stop)
    {
        var messages = new List<object> { new { role = "system", content = SystemText(profile, language) } };
        foreach (Exchange line in earlier)
        {
            messages.Add(new { role = "user", content = AsMessage(line.Heard) });
            messages.Add(new { role = "assistant", content = line.English });
        }
        messages.Add(new { role = "user", content = AsMessage(heard) });

        // Qwen's own settings for answering without thinking. No presence or repetition penalty: KoboldCpp
        // applies it to the prompt too, and then the model can't end its reply.
        var request = new
        {
            messages,
            max_tokens = 300,
            temperature = 0.7,
            top_p = 0.8,
            top_k = 20,
            chat_template_kwargs = new { enable_thinking = false },
        };

        try
        {
            using HttpResponseMessage response =
                await _http.PostAsJsonAsync($"{settings.Translation.LocalUrl}/v1/chat/completions", request, stop);
            response.EnsureSuccessStatusCode();
            using JsonDocument reply = JsonDocument.Parse(await response.Content.ReadAsStringAsync(stop));
            string english = reply.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()?.Trim() ?? "";
            return english == "-" ? "" : english;
        }
        catch (HttpRequestException ex) when (ex.HttpRequestError == HttpRequestError.ConnectionError)
        {
            throw new UserError($"No model is running at {settings.Translation.LocalUrl}. Start KoboldCpp (Translate).");
        }
    }

    // Earlier lines must show both versions too: they're the example of answering two with one translation.
    private static string AsMessage(IReadOnlyList<string> heard) =>
        heard.Count == 1 ? heard[0] : string.Join('\n', heard.Select((text, i) => $"{i + 1}: {text}"));

    internal static string SystemText(Profile profile, SpokenLanguage language)
    {
        var text = new StringBuilder(Instructions);
        if (language != SpokenLanguage.Auto)
            text.Append($"\n\nThe speech is in {language.Name}.");
        if (profile.Title.Length > 0)
            text.Append($"\n\nThis is from: {profile.Title}");
        if (profile.Names.Count > 0)
        {
            text.Append("\n\nNames, and how to write them (speech recognition may spell them with other characters that sound the same):");
            foreach ((string original, string english) in profile.Names)
                text.Append($"\n{original} = {english}");
        }
        if (profile.Notes.Length > 0)
            text.Append("\n\n").Append(profile.Notes);
        return text.ToString();
    }
}
