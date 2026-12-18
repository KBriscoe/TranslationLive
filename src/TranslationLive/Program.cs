using TranslationLive;
using TranslationLive.Audio;
using TranslationLive.Speech;
using TranslationLive.Translation;

// translation-live                                             listen to something, with typed commands
// translation-live <file> [--language <name>] [--profile <name>] [--no-translate]
//                                                              translate a recording and exit

Console.OutputEncoding = System.Text.Encoding.UTF8;
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { ContentRootPath = AppContext.BaseDirectory });
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true);

Settings settings = builder.Configuration.Get<Settings>() ?? new Settings();
builder.Services.AddSingleton(settings);
builder.Services.AddSingleton(new HttpClient { Timeout = TimeSpan.FromSeconds(30) });
builder.Services.AddSingleton<ITranslator, LocalTranslator>();
builder.Services.AddSingleton<ITranslator, DeepLTranslator>();
builder.Services.AddSingleton<ITranslator, GoogleTranslator>();
builder.Services.AddSingleton<TranslatorSwitch>();
builder.Services.AddSingleton<ISubtitleView, TerminalView>();
builder.Services.AddSingleton<LiveTranslation>();

try
{
    NativeLog.SendTo(Path.Combine(settings.Folder, "speech.log"));
    if (args.Length == 0)
    {
        builder.Services.AddHostedService<Commands>();
        await builder.Build().RunAsync();
        return 0;
    }

    string file = args[0];
    if (!File.Exists(file))
        throw new UserError($"There's no file {file}");
    Profile profile = Option("--profile") is { } name ? Profile.Load(settings.ProfilesFolder, name) : Profile.None;
    SpokenLanguage language = SpokenLanguage.Find(Option("--language") ?? profile.Language ?? settings.Speech.Language);

    using IHost host = builder.Build();
    using var stop = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
    await host.Services.GetRequiredService<LiveTranslation>()
        .RunAsync(PipeWire.ReadFileAsync(file, stop.Token), profile, language, !args.Contains("--no-translate"), stop.Token);
    return 0;
}
catch (UserError ex)
{
    Console.WriteLine(ex.Message);
    return 1;
}
catch (OperationCanceledException)
{
    return 130;
}

string? Option(string option)
{
    int at = Array.IndexOf(args, option);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}
