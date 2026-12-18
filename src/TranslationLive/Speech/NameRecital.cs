namespace TranslationLive.Speech;

/// <summary>
/// Given a list of names to listen for, Qwen3-ASR recites the list when a sound has no clear words in it
/// (13 of 200 phrases in the benchmark). Real speech holds more than names.
/// </summary>
public static class NameRecital
{
    public static bool Is(string text, IEnumerable<string> names)
    {
        string all = Letters(text);
        string rest = all;
        int found = 0;
        foreach (string name in names.Select(Letters).Where(n => n.Length > 0).Distinct().OrderByDescending(n => n.Length))
        {
            if (!all.Contains(name)) continue;
            found++;
            rest = rest.Replace(name, "");
        }
        return found >= 3 && rest.Length <= all.Length * 0.2;
    }

    private static string Letters(string text) =>
        string.Concat(text.Where(char.IsLetterOrDigit)).ToLowerInvariant();
}
