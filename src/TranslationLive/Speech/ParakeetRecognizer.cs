using SherpaOnnx;
using TranslationLive.Audio;

namespace TranslationLive.Speech;

/// <summary>
/// European languages, with two models that share a design but not their mistakes: Parakeet v3 and Parakeet
/// Ultra. Together they take less time than one Qwen3-ASR.
/// </summary>
public sealed class ParakeetRecognizer : IRecognizer
{
    private readonly OfflineRecognizer[] _models;
    private readonly SpokenLanguage _language;

    public ParakeetRecognizer(string modelsFolder, IEnumerable<string> models, int threads, SpokenLanguage language)
    {
        _language = language;
        _models = [.. models.AsParallel().AsOrdered().Select(model => Load(Path.Combine(modelsFolder, model), threads / 2))];
    }

    public IReadOnlyList<string> Recognize(Phrase phrase)
    {
        string[] heard = [.. _models.AsParallel().AsOrdered().Select(model => Recognize(model, phrase)).Where(_language.CouldBe)];
        return [.. heard.DistinctBy(text => string.Concat(text.Where(char.IsLetterOrDigit)).ToLowerInvariant())];
    }

    public void Dispose() => Array.ForEach(_models, m => m.Dispose());

    private static string Recognize(OfflineRecognizer model, Phrase phrase)
    {
        using OfflineStream stream = model.CreateStream();
        stream.AcceptWaveform(PipeWire.SampleRate, phrase.Samples);
        model.Decode(stream);
        return stream.Result.Text.Trim();
    }

    private static OfflineRecognizer Load(string folder, int threads)
    {
        if (!Directory.Exists(folder))
            throw new UserError($"The speech model is missing: {folder}");

        var config = new OfflineRecognizerConfig();
        config.FeatConfig.SampleRate = PipeWire.SampleRate;
        config.ModelConfig.NumThreads = threads;
        config.ModelConfig.ModelType = "nemo_transducer";
        config.ModelConfig.Tokens = Path.Combine(folder, "tokens.txt");
        config.ModelConfig.Transducer.Encoder = Path.Combine(folder, "encoder.int8.onnx");
        config.ModelConfig.Transducer.Decoder = Path.Combine(folder, "decoder.int8.onnx");
        config.ModelConfig.Transducer.Joiner = Path.Combine(folder, "joiner.int8.onnx");
        return new OfflineRecognizer(config);
    }
}
