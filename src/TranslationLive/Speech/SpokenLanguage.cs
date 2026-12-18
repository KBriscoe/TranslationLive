namespace TranslationLive.Speech;

public enum Script { Latin, Cyrillic, Greek, Other }

/// <summary>The language being spoken. It decides which models listen, and tells the translator what to expect.</summary>
/// <param name="European">One of the 25 languages Parakeet knows, and hears much better than Qwen3-ASR does.</param>
public sealed record SpokenLanguage(string Name, bool European, Script Script)
{
    /// <summary>Found anew for every phrase, so it can drift with unclear speech.</summary>
    public static readonly SpokenLanguage Auto = new("Auto", false, Script.Other);

    private static readonly SpokenLanguage[] All =
    [
        Auto,
        .. new[] { "Chinese", "Cantonese", "Japanese", "Korean", "Arabic", "Hindi", "Indonesian", "Thai", "Turkish", "Vietnamese" }
            .Select(name => new SpokenLanguage(name, false, Script.Other)),
        .. new[] { "Croatian", "Czech", "Danish", "Dutch", "English", "Estonian", "Finnish", "French", "German", "Hungarian",
            "Italian", "Latvian", "Lithuanian", "Maltese", "Polish", "Portuguese", "Romanian", "Slovak", "Slovenian", "Spanish", "Swedish" }
            .Select(name => new SpokenLanguage(name, true, Script.Latin)),
        .. new[] { "Bulgarian", "Russian", "Ukrainian" }.Select(name => new SpokenLanguage(name, true, Script.Cyrillic)),
        new("Greek", true, Script.Greek),
    ];

    public static SpokenLanguage Find(string name) =>
        Array.Find(All, l => l.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
        ?? throw new UserError($"Languages: {string.Join(", ", All.Select(l => l.Name))}");

    /// <summary>False when most letters are from an alphabet this language doesn't use: that was noise, not speech.</summary>
    public bool CouldBe(string text)
    {
        if (Script == Script.Other) return true;
        int letters = text.Count(char.IsLetter);
        return letters > 0 && text.Count(c => char.IsLetter(c) && ScriptOf(c) == Script) * 2 > letters;
    }

    private static Script ScriptOf(char c) => c switch
    {
        < 'ɐ' or (>= 'Ḁ' and < 'ἀ') => Script.Latin,
        >= 'Ͱ' and < 'Ѐ' or (>= 'ἀ' and < ' ') => Script.Greek,
        >= 'Ѐ' and < '԰' => Script.Cyrillic,
        _ => Script.Other,
    };
}
