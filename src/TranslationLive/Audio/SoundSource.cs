using System.Text.Json;

namespace TranslationLive.Audio;

public enum SourceKind { App, Output, Microphone }

/// <summary>Something that can be listened to: one app, everything an output plays, or a microphone.</summary>
/// <param name="Id">The stream's index for an app, the PulseAudio source name otherwise.</param>
public sealed record SoundSource(SourceKind Kind, string Name, string Detail, string Id)
{
    public override string ToString() => Kind switch
    {
        SourceKind.App => $"App: {Name}{(Detail.Length > 0 ? $" ({Detail})" : "")}",
        SourceKind.Output => $"Everything playing on: {Name}",
        _ => $"Microphone: {Name}",
    };

    public static async Task<List<SoundSource>> ListAsync(CancellationToken stop = default)
    {
        string apps = await PipeWire.PactlAsync("sink-inputs", stop);
        string sources = await PipeWire.PactlAsync("sources", stop);
        return [.. ParseApps(apps), .. ParseSources(sources)];
    }

    /// <summary>
    /// What to listen to once this one has ended: the same thing again (a video resumed), or a stream the app
    /// opened since (the next video). Never one that was already playing beside it, like another browser tab.
    /// </summary>
    internal SoundSource? Next(List<SoundSource> now, IReadOnlySet<string> others)
    {
        if (Kind != SourceKind.App)
            return now.Find(s => s.Id == Id);
        List<SoundSource> same = now.FindAll(s => s.Kind == SourceKind.App && s.Name == Name && s.Id != Id);
        return same.Find(s => !others.Contains(s.Id) && s.Detail == Detail) ?? same.Find(s => !others.Contains(s.Id));
    }

    internal static List<SoundSource> ParseApps(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var found = new List<SoundSource>();
        foreach (JsonElement stream in doc.RootElement.EnumerateArray())
        {
            JsonElement properties = stream.GetProperty("properties");
            string title = Text(properties, "media.name");
            string name = Text(properties, "application.name");
            if (name.Length == 0) name = Text(properties, "node.name");
            if (name.Length == 0) name = "Unknown app";
            found.Add(new SoundSource(SourceKind.App, name, title == name ? "" : title,
                stream.GetProperty("index").GetInt64().ToString()));
        }
        return found;
    }

    internal static List<SoundSource> ParseSources(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var outputs = new List<SoundSource>();
        var microphones = new List<SoundSource>();
        foreach (JsonElement source in doc.RootElement.EnumerateArray())
        {
            string id = Text(source, "name");
            string description = Text(source, "description");
            if (id.EndsWith(".monitor"))
                outputs.Add(new SoundSource(SourceKind.Output, description.Replace("Monitor of ", ""), "", id));
            else
                microphones.Add(new SoundSource(SourceKind.Microphone, description, "", id));
        }
        return [.. outputs, .. microphones];
    }

    private static string Text(JsonElement element, string property) =>
        element.TryGetProperty(property, out JsonElement value) ? value.GetString() ?? "" : "";
}
