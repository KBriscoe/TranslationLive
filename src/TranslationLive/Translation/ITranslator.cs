using TranslationLive.Speech;

namespace TranslationLive.Translation;

/// <param name="Heard">One entry, or two attempts at hearing the same speech.</param>
public sealed record Exchange(IReadOnlyList<string> Heard, string English);

public interface ITranslator
{
    string Name { get; }

    /// <param name="heard">What was said; a second entry is another attempt at hearing the same speech.</param>
    /// <param name="earlier">What was said just before, oldest first.</param>
    /// <returns>The English, or nothing when no sense could be made of it.</returns>
    Task<string> TranslateAsync(IReadOnlyList<string> heard, IReadOnlyList<Exchange> earlier, Profile profile, SpokenLanguage language,
        CancellationToken stop);
}
