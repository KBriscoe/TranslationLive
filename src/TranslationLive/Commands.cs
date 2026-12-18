using TranslationLive.Audio;
using TranslationLive.Speech;
using TranslationLive.Translation;

namespace TranslationLive;

/// <summary>The commands typed in the terminal.</summary>
public sealed class Commands(Settings settings, LiveTranslation live, TranslatorSwitch translators, ISubtitleView view,
    IHostApplicationLifetime app) : BackgroundService
{
    private const string Help = """
        list              what can be listened to (kept up to date while not listening)
        listen <number>   start translating it
        stop              stop listening
        language <name>   what's spoken, like Spanish: much better than Auto when you know it
        profile <name>    names and notes for a game ("profile none" for none)
        switch <name>     translator: Local, DeepL or Google
        quit
        """;

    private readonly SourceList _sources = new();
    private Profile _profile = Profile.None;
    private SpokenLanguage _language = SpokenLanguage.Find(settings.Speech.Language);
    private SoundSource? _source;
    private CancellationTokenSource? _stopListening;
    private Task _listening = Task.CompletedTask;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        await Task.Yield();
        Console.WriteLine(Help);
        _ = KeepListCurrentAsync(stop);
        while (!stop.IsCancellationRequested)
        {
            // ReadLine can't be cancelled; WaitAsync lets Ctrl+C through.
            string? line = await Task.Run(Console.ReadLine, CancellationToken.None).WaitAsync(stop);
            if (line is null || line.Trim() is "quit" or "exit")
                break;
            if (line.Trim().Length > 0)
                await RunAsync(line.Trim(), stop);
        }
        await StopListeningAsync();
        app.StopApplication();
    }

    private async Task RunAsync(string line, CancellationToken stop)
    {
        string[] parts = line.Split(' ', 2, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        string argument = parts.Length > 1 ? parts[1] : "";
        try
        {
            switch (parts[0].ToLowerInvariant())
            {
                case "list":
                    await UpdateListAsync(stop);
                    ShowList();
                    break;
                case "listen":
                    if (!int.TryParse(argument, out int number))
                        throw new UserError("Type the number from the list: listen 1");
                    await UpdateListAsync(stop);
                    lock (_sources)
                        _source = _sources.Find(number) ?? throw new UserError($"There's no {number} in the list, or it has closed.");
                    await StartListeningAsync(stop);
                    break;
                case "stop":
                    await StopListeningAsync();
                    _source = null;
                    await UpdateListAsync(stop);
                    ShowList();
                    break;
                case "language":
                    _language = SpokenLanguage.Find(argument);
                    if (_source is not null)
                        await StartListeningAsync(stop);
                    break;
                case "profile":
                    _profile = argument switch
                    {
                        "" => throw new UserError($"Profiles: {Profile.Available(settings.ProfilesFolder)}"),
                        "none" => Profile.None,
                        _ => Profile.Load(settings.ProfilesFolder, argument),
                    };
                    if (_profile.Language is { } spoken)
                        _language = SpokenLanguage.Find(spoken);
                    if (_source is not null)
                        await StartListeningAsync(stop);
                    break;
                case "switch":
                    translators.Use(argument);
                    break;
                default:
                    Console.WriteLine(Help);
                    break;
            }
        }
        catch (UserError ex)
        {
            view.Problem(ex.Message);
        }
    }

    // Changes are only shown while nothing is being translated, so they don't land between the lines.
    private async Task KeepListCurrentAsync(CancellationToken stop)
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
            do
            {
                List<string> changes = await UpdateListAsync(stop);
                if (_source is null)
                    changes.ForEach(view.Note);
            } while (await timer.WaitForNextTickAsync(stop));
        }
        catch (OperationCanceledException) { }
        catch (UserError ex)
        {
            view.Problem(ex.Message);
        }
    }

    private async Task<List<string>> UpdateListAsync(CancellationToken stop)
    {
        List<SoundSource> now = await SoundSource.ListAsync(stop);
        lock (_sources)
            return _sources.Update(now, DateTime.Now);
    }

    private void ShowList()
    {
        lock (_sources)
            _sources.Renumber().ForEach(view.Note);
    }

    private async Task StartListeningAsync(CancellationToken stop)
    {
        await StopListeningAsync();
        _stopListening = CancellationTokenSource.CreateLinkedTokenSource(stop);
        Console.WriteLine($"{_source} · {_language.Name} · {(_profile.Title.Length > 0 ? _profile.Title : "no profile")} · {translators.Current.Name}");
        _listening = ListenAsync(_source!, _stopListening.Token);
    }

    private async Task ListenAsync(SoundSource source, CancellationToken stop)
    {
        try
        {
            await live.RunAsync(PipeWire.ListenAsync(source, view.Note, stop), _profile, _language, translate: true, stop);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        catch (Exception ex)
        {
            view.Problem(ex is UserError ? ex.Message : $"Listening stopped: {ex}");
        }
    }

    private async Task StopListeningAsync()
    {
        _stopListening?.Cancel();
        await _listening;
        _stopListening?.Dispose();
        _stopListening = null;
    }
}
