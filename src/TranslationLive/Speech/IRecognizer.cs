namespace TranslationLive.Speech;

public interface IRecognizer : IDisposable
{
    /// <summary>
    /// What was said. Two entries when two models heard it differently, for the translator to work out the
    /// right one; none when there were no words.
    /// </summary>
    IReadOnlyList<string> Recognize(Phrase phrase);
}
