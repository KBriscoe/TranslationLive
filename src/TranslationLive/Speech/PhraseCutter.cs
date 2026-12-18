using SherpaOnnx;
using TranslationLive.Audio;

namespace TranslationLive.Speech;

/// <summary>Cuts a stream of sound into phrases at the pauses (Silero voice detection).</summary>
public sealed class PhraseCutter : IDisposable
{
    private const int Window = 512;
    private const int KeepSeconds = 40; // well past the longest phrase the detector returns

    private readonly VoiceActivityDetector _detector;
    private readonly int _padding;
    private readonly List<float> _pending = [];
    private readonly List<float> _heard = [];
    private long _heardStart;  // position of _heard[0] in the whole stream
    private long _previousEnd; // so one phrase's padding never repeats the end of the last

    public PhraseCutter(string modelPath, SpeechSettings settings)
    {
        if (!File.Exists(modelPath))
            throw new UserError($"The voice detection model is missing: {modelPath}");

        var config = new VadModelConfig { SampleRate = PipeWire.SampleRate };
        config.SileroVad.Model = modelPath;
        config.SileroVad.Threshold = settings.Threshold;
        config.SileroVad.MinSilenceDuration = settings.PauseSeconds;
        config.SileroVad.MinSpeechDuration = 0.2f;
        config.SileroVad.MaxSpeechDuration = settings.MaxPhraseSeconds;
        config.SileroVad.WindowSize = Window;
        _detector = new VoiceActivityDetector(config, KeepSeconds);
        _padding = (int)(settings.PaddingSeconds * PipeWire.SampleRate);
    }

    public bool InSpeech => _detector.IsSpeechDetected();

    public List<Phrase> Add(float[] samples)
    {
        _heard.AddRange(samples);
        _pending.AddRange(samples);
        int used = 0;
        for (; _pending.Count - used >= Window; used += Window)
            _detector.AcceptWaveform([.. _pending.GetRange(used, Window)]);
        _pending.RemoveRange(0, used);

        List<Phrase> phrases = Take();
        int extra = _heard.Count - KeepSeconds * PipeWire.SampleRate;
        if (extra > PipeWire.SampleRate)
        {
            _heard.RemoveRange(0, extra);
            _heardStart += extra;
        }
        return phrases;
    }

    public List<Phrase> Finish()
    {
        _detector.Flush();
        return Take();
    }

    private List<Phrase> Take()
    {
        var phrases = new List<Phrase>();
        for (; !_detector.IsEmpty(); _detector.Pop())
        {
            SpeechSegment segment = _detector.Front();
            long end = segment.Start + segment.Samples.Length;
            long from = Math.Max(Math.Max(segment.Start - _padding, _previousEnd), _heardStart);
            long to = Math.Min(end + _padding, _heardStart + _heard.Count);
            _previousEnd = end;
            phrases.Add(new Phrase(TimeSpan.FromSeconds((double)from / PipeWire.SampleRate),
                [.. _heard.GetRange((int)(from - _heardStart), (int)(to - from))], DateTime.Now));
        }
        return phrases;
    }

    public void Dispose() => _detector.Dispose();
}
