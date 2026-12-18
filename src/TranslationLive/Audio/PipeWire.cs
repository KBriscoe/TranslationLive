using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace TranslationLive.Audio;

/// <summary>Sound as 16 kHz mono samples, from PipeWire (through its PulseAudio tools) or from a file.</summary>
public static class PipeWire
{
    public const int SampleRate = 16000;
    private static readonly TimeSpan WaitQuietly = TimeSpan.FromSeconds(4);
    private const int ChunkBytes = SampleRate / 20 * 2; // 50 ms

    public static async Task<string> PactlAsync(string list, CancellationToken stop)
    {
        using Process process = Start("pactl", ["-f", "json", "list", list]);
        string json = await process.StandardOutput.ReadToEndAsync(stop);
        await process.WaitForExitAsync(stop);
        if (process.ExitCode != 0)
            throw new UserError($"pactl couldn't list {list}: {(await process.StandardError.ReadToEndAsync(stop)).Trim()}");
        return json;
    }

    /// <summary>Listens until cancelled. When an app's stream ends, the one that takes its place is picked up.</summary>
    /// <param name="tell">Gets a line when there's nothing to hear for a while, and when something else is picked up.</param>
    public static async IAsyncEnumerable<float[]> ListenAsync(SoundSource source, Action<string> tell,
        [EnumeratorCancellation] CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            HashSet<string> others = [.. (await SoundSource.ListAsync(stop)).Select(s => s.Id)];

            // Without these, PipeWire connects the recorder to the microphone when the app's stream ends
            // (parec can't turn that off).
            string properties = "node.dont-reconnect = true, node.dont-fallback = true";
            string target = source.Id;
            if (source.Kind == SourceKind.Output)
            {
                properties += ", stream.capture.sink = true";
                target = target[..^".monitor".Length];
            }
            await foreach (float[] chunk in ReadAsync("pw-record",
                ["--target", target, "-P", $"{{ {properties} }}", "--raw", "--format", "s16",
                 "--rate", $"{SampleRate}", "--channels", "1", "--latency", "50ms", "-"], stop))
                yield return chunk;

            SoundSource? next;
            DateTime ended = DateTime.Now;
            bool told = false;
            do
            {
                await Task.Delay(100, stop);
                next = source.Next(await SoundSource.ListAsync(stop), others);
                if (next is null && !told && DateTime.Now - ended > WaitQuietly)
                {
                    tell($"Closed: {source}. Waiting for {source.Name} to play something else, or pick another from the list.");
                    told = true;
                }
            } while (next is null);
            if (told || next.Detail != source.Detail)
                tell($"Now listening to {next}");
            source = next;
        }
    }

    /// <summary>The sound of any audio or video file, as fast as it can be decoded.</summary>
    public static IAsyncEnumerable<float[]> ReadFileAsync(string path, CancellationToken stop) =>
        ReadAsync("ffmpeg", ["-v", "error", "-i", path, "-vn", "-ac", "1", "-ar", $"{SampleRate}", "-f", "s16le", "-"], stop);

    private static async IAsyncEnumerable<float[]> ReadAsync(string program, string[] arguments, [EnumeratorCancellation] CancellationToken stop)
    {
        using Process process = Start(program, arguments);
        // Read errors as they come: a full pipe nobody empties would block the program.
        Task<string> errors = process.StandardError.ReadToEndAsync(CancellationToken.None);
        long total = 0;
        try
        {
            Stream output = process.StandardOutput.BaseStream;
            byte[] buffer = new byte[ChunkBytes];
            int read;
            while ((read = await output.ReadAtLeastAsync(buffer, ChunkBytes, throwOnEndOfStream: false, stop)) > 1)
            {
                float[] samples = new float[read / 2];
                for (int i = 0; i < samples.Length; i++)
                    samples[i] = BitConverter.ToInt16(buffer, i * 2) / 32768f;
                total += read;
                yield return samples;
            }
        }
        finally
        {
            if (!process.HasExited)
                process.Kill();
        }

        string message = (await errors).Trim();
        if (total == 0 && message.Length > 0)
            throw new UserError($"{program}: {message}");
    }

    private static Process Start(string program, string[] arguments)
    {
        var info = new ProcessStartInfo(program, arguments) { RedirectStandardOutput = true, RedirectStandardError = true };
        try
        {
            return Process.Start(info)!;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            throw new UserError($"{program} isn't installed.");
        }
    }
}
