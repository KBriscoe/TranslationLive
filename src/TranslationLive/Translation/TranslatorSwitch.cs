namespace TranslationLive.Translation;

/// <summary>The translator in use. Can be changed while listening.</summary>
public sealed class TranslatorSwitch
{
    private readonly ITranslator[] _all;

    public TranslatorSwitch(IEnumerable<ITranslator> all, Settings settings)
    {
        _all = [.. all];
        Current = Find(settings.Translation.Provider);
    }

    public ITranslator Current { get; private set; }

    public void Use(string name) => Current = Find(name);

    private ITranslator Find(string name) =>
        _all.FirstOrDefault(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
        ?? throw new UserError($"There's no translator \"{name}\". Available: {string.Join(", ", _all.Select(t => t.Name))}");
}
