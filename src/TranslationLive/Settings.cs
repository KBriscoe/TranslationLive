namespace TranslationLive;

public sealed class Settings
{
    public string DataFolder { get; set; } = "~/.local/share/translation-live";
    public SpeechSettings Speech { get; set; } = new();
    public TranslationSettings Translation { get; set; } = new();

    public string ModelsFolder => Path.Combine(Folder, "models");
    public string ProfilesFolder => Path.Combine(Folder, "profiles");

    public string Folder => DataFolder.StartsWith("~/")
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), DataFolder[2..])
        : DataFolder;
}

/// <summary>How sound is cut into phrases and recognized. The defaults were measured: see README, "Recognition".</summary>
public sealed class SpeechSettings
{
    public string Language { get; set; } = "Auto";
    public string Model { get; set; } = "";
    public string[] EuropeanModels { get; set; } = [];
    public int Threads { get; set; } = 8;
    public float Threshold { get; set; } = 0.3f;
    public float PauseSeconds { get; set; } = 0.3f;
    public float PaddingSeconds { get; set; } = 0.2f;
    public float MaxPhraseSeconds { get; set; } = 6;
}

public sealed class TranslationSettings
{
    public string Provider { get; set; } = "Local";
    public string LocalUrl { get; set; } = "http://127.0.0.1:5001";
    public string DeepLKey { get; set; } = "";
    public string GoogleKey { get; set; } = "";
}
