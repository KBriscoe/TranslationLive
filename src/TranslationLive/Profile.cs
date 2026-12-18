using System.Text.Json;

namespace TranslationLive;

/// <summary>
/// What's known about one game or show: names as they're spoken (with their English), and notes for the
/// translator. The recognizer listens for the names; the translator spells them the same way every time.
/// </summary>
public sealed record Profile(string Title, IReadOnlyDictionary<string, string> Names, string Notes, string? Language = null)
{
    public static readonly Profile None = new("", new Dictionary<string, string>(), "");

    public static Profile Load(string folder, string name)
    {
        string path = Path.Combine(folder, name + ".json");
        if (!File.Exists(path))
            throw new UserError($"There's no profile \"{name}\" in {folder}. Available: {Available(folder)}");

        try
        {
            var file = JsonSerializer.Deserialize<ProfileFile>(File.ReadAllText(path), JsonSerializerOptions.Web);
            return new Profile(file?.Title ?? name, file?.Names ?? [], file?.Notes ?? "", file?.Language);
        }
        catch (JsonException ex)
        {
            throw new UserError($"{path} isn't valid JSON: {ex.Message}");
        }
    }

    public static string Available(string folder)
    {
        string[] names = Directory.Exists(folder)
            ? [.. Directory.GetFiles(folder, "*.json").Select(f => Path.GetFileNameWithoutExtension(f)).Order()]
            : [];
        return names.Length > 0 ? string.Join(", ", names) : "none";
    }

    private sealed record ProfileFile(string? Title, Dictionary<string, string>? Names, string? Notes, string? Language);
}

/// <summary>A problem the user can fix; its message is shown as it is, without a stack trace.</summary>
public sealed class UserError(string message) : Exception(message);
