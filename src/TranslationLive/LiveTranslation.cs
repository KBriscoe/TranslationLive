using System.Threading.Channels;
using TranslationLive.Audio;
using TranslationLive.Speech;
using TranslationLive.Translation;

namespace TranslationLive;

/// <summary>
/// Sound → phrases → text → English. Each step runs on its own and hands over in order, so a slow
/// translation never loses sound and lines never overtake each other.
/// </summary>
public sealed class LiveTranslation(Settings settings, TranslatorSwitch translators, ISubtitleView view) : IDisposable
{
    // Earlier lines the translator sees. Cut back in one go rather than one per line: the unchanged start
    // of the conversation is what lets KoboldCpp reuse its work from the last request.
    private const int MostEarlierLines = 24;
    private const int EarlierLinesKept = 12;

    private static readonly TimeSpan QuietAfter = TimeSpan.FromMilliseconds(400);

    private IRecognizer? _recognizer;
    private (Profile, SpokenLanguage)? _recognizerFor;

    /// <summary>One source at a time: end the last run before starting the next.</summary>
    /// <param name="translate">False shows only what was recognized.</param>
    public async Task RunAsync(IAsyncEnumerable<float[]> sound, Profile profile, SpokenLanguage language, bool translate,
        CancellationToken stop)
    {
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(stop);
        var chunks = Channel.CreateUnbounded<float[]>();
        var phrases = Channel.CreateUnbounded<Phrase>();
        var lines = Channel.CreateUnbounded<(Phrase Phrase, IReadOnlyList<string> Heard)>();

        Task[] steps =
        [
            Step(chunks.Writer, async () =>
            {
                await foreach (float[] chunk in sound.WithCancellation(ended.Token))
                    chunks.Writer.TryWrite(chunk);
            }),
            Step(phrases.Writer, () => CutAsync(chunks.Reader, phrases.Writer, ended.Token)),
            Step(lines.Writer, () => RecognizeAsync(phrases.Reader, lines.Writer, profile, language, ended.Token)),
            Step<int>(null, () => TranslateAsync(lines.Reader, profile, language, translate, ended.Token)),
        ];
        await Task.WhenAll(steps);

        // Runs one step, tells the next one when there's nothing more to come, and stops them all if it fails.
        Task Step<T>(ChannelWriter<T>? output, Func<Task> work) => Task.Run(async () =>
        {
            try
            {
                await work();
            }
            catch
            {
                ended.Cancel();
                throw;
            }
            finally
            {
                output?.TryComplete();
            }
        }, CancellationToken.None);
    }

    private async Task CutAsync(ChannelReader<float[]> chunks, ChannelWriter<Phrase> phrases, CancellationToken stop)
    {
        using var cutter = new PhraseCutter(Path.Combine(settings.ModelsFolder, "silero_vad.onnx"), settings.Speech);
        while (true)
        {
            Task<bool> more = chunks.WaitToReadAsync(stop).AsTask();
            // A paused app sends nothing at all, not silence, and the last phrase would never end.
            while (cutter.InSpeech && await Task.WhenAny(more, Task.Delay(QuietAfter, stop)) != more)
                Send(cutter.Add(new float[(int)(QuietAfter.TotalSeconds * PipeWire.SampleRate)]));
            if (!await more)
                break;
            while (chunks.TryRead(out float[]? chunk))
                Send(cutter.Add(chunk));
        }
        Send(cutter.Finish());

        void Send(List<Phrase> found) => found.ForEach(p => phrases.TryWrite(p));
    }

    private async Task RecognizeAsync(ChannelReader<Phrase> phrases, ChannelWriter<(Phrase, IReadOnlyList<string>)> lines, Profile profile,
        SpokenLanguage language, CancellationToken stop)
    {
        IRecognizer recognizer = RecognizerFor(profile, language);
        view.Ready();
        await foreach (Phrase phrase in phrases.ReadAllAsync(stop))
        {
            IReadOnlyList<string> heard = recognizer.Recognize(phrase);
            if (heard.Count == 0) continue;
            view.Heard(phrase, heard[0]);
            lines.TryWrite((phrase, heard));
        }
    }

    private async Task TranslateAsync(ChannelReader<(Phrase Phrase, IReadOnlyList<string> Heard)> lines, Profile profile,
        SpokenLanguage language, bool translate, CancellationToken stop)
    {
        var earlier = new List<Exchange>();
        await foreach ((Phrase phrase, IReadOnlyList<string> heard) in lines.ReadAllAsync(stop))
        {
            if (!translate) continue;
            try
            {
                string english = await translators.Current.TranslateAsync(heard, earlier, profile, language, stop);
                if (english.Length == 0) continue;
                view.Translated(phrase, english);
                earlier.Add(new Exchange(heard, english));
                if (earlier.Count > MostEarlierLines)
                    earlier.RemoveRange(0, earlier.Count - EarlierLinesKept);
            }
            catch (Exception ex) when (ex is UserError or HttpRequestException or TimeoutException
                || ex is TaskCanceledException && !stop.IsCancellationRequested)
            {
                view.Problem(ex.Message); // this line is lost; keep listening
            }
        }
    }

    // Loading takes over a second, so it's kept between sources. The names and the language are part of it.
    private IRecognizer RecognizerFor(Profile profile, SpokenLanguage language)
    {
        if (_recognizer is null || _recognizerFor != (profile, language))
        {
            _recognizer?.Dispose();
            _recognizer = null;
            SpeechSettings speech = settings.Speech;
            _recognizer = language.European
                ? new ParakeetRecognizer(settings.ModelsFolder, speech.EuropeanModels, speech.Threads, language)
                : new QwenRecognizer(Path.Combine(settings.ModelsFolder, speech.Model), speech.Threads, profile.Names.Keys);
            _recognizerFor = (profile, language);
        }
        return _recognizer;
    }

    public void Dispose() => _recognizer?.Dispose();
}
