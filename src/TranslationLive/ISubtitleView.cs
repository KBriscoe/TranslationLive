using TranslationLive.Speech;

namespace TranslationLive;

/// <summary>Where the lines appear.</summary>
public interface ISubtitleView
{
    void Ready();
    void Heard(Phrase phrase, string text);
    void Translated(Phrase phrase, string english);
    void Problem(string message);
    void Note(string message);
}

public sealed class TerminalView : ISubtitleView
{
    private readonly Lock _writing = new();
    private string _lastProblem = "";

    public void Ready() => Write("Listening.", ConsoleColor.DarkGray);

    public void Heard(Phrase phrase, string text) => Write($"{phrase.Start:hh\\:mm\\:ss}  {text}", ConsoleColor.DarkGray);

    public void Translated(Phrase phrase, string english)
    {
        _lastProblem = "";
        Write($"{phrase.Start:hh\\:mm\\:ss}  {english}  ", null, $"({(DateTime.Now - phrase.HeardAt).TotalSeconds:0.0} s)");
    }

    public void Problem(string message)
    {
        if (message == _lastProblem) return; // once, not on every line
        _lastProblem = message;
        Write(message, ConsoleColor.Yellow);
    }

    public void Note(string message) => Write(message, ConsoleColor.Cyan);

    private void Write(string text, ConsoleColor? color, string faint = "")
    {
        lock (_writing)
        {
            if (color is { } c) Console.ForegroundColor = c;
            Console.Write(text);
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine(faint);
            Console.ResetColor();
        }
    }
}
