using SherpaOnnx;
using TranslationLive.Audio;

namespace TranslationLive.Speech;

/// <summary>
/// Qwen3-ASR: the best of those tested for Chinese, and the only one that listens for names. It finds the
/// language by itself.
/// </summary>
public sealed class QwenRecognizer : IRecognizer
{
    private readonly OfflineRecognizer _recognizer;
    private readonly string[] _names;

    public QwenRecognizer(string modelFolder, int threads, IEnumerable<string> names)
    {
        if (!Directory.Exists(modelFolder))
            throw new UserError($"The speech model is missing: {modelFolder}");

        _names = [.. names];
        var config = new OfflineRecognizerConfig();
        config.FeatConfig.SampleRate = PipeWire.SampleRate;
        config.FeatConfig.FeatureDim = 128;
        config.ModelConfig.NumThreads = threads;
        config.ModelConfig.Tokens = "";
        config.ModelConfig.Qwen3Asr.ConvFrontend = Path.Combine(modelFolder, "conv_frontend.onnx");
        config.ModelConfig.Qwen3Asr.Encoder = Path.Combine(modelFolder, "encoder.int8.onnx");
        config.ModelConfig.Qwen3Asr.Decoder = Path.Combine(modelFolder, "decoder.int8.onnx");
        config.ModelConfig.Qwen3Asr.Tokenizer = Path.Combine(modelFolder, "tokenizer");
        config.ModelConfig.Qwen3Asr.Hotwords = string.Join(',', _names);
        _recognizer = new OfflineRecognizer(config);
    }

    public IReadOnlyList<string> Recognize(Phrase phrase)
    {
        using OfflineStream stream = _recognizer.CreateStream();
        stream.AcceptWaveform(PipeWire.SampleRate, phrase.Samples);
        _recognizer.Decode(stream);
        // Unclear speech can make it start over, leaving its own marker in the text: "...language Spanish<asr_text>..."
        string text = stream.Result.Text.Split("<asr_text>")[^1].Trim();
        return !text.Any(char.IsLetterOrDigit) || NameRecital.Is(text, _names) ? [] : [text];
    }

    public void Dispose() => _recognizer.Dispose();
}
