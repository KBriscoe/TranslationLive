using TranslationLive.Services;
using TranslationLive.Services.Interface;

namespace TranslationLive;

public class TranslationLiveApplication(
IAudioStreamService audioStreamService,
ILocalFileService localFileService,
ConsoleCommandProcessor consoleCommandProcessor,
ILogger<TranslationLiveApplication> logger) : BackgroundService
{
    private readonly IAudioStreamService _audioStreamService = audioStreamService;
    private readonly ILocalFileService _localFileService = localFileService;
    private readonly ConsoleCommandProcessor _consoleCommandProcessor = consoleCommandProcessor;
    private readonly ILogger<TranslationLiveApplication> _logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("TranslationLive service is starting.");

        stoppingToken.Register(() => _logger.LogInformation("TranslationLive service is stopping."));

        Task consoleTask = _consoleCommandProcessor.StartProcessingAsync(stoppingToken);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
            }
        }
        finally
        {
            _logger.LogInformation("Performing cleanup tasks...");
        }

        await consoleTask; // Ensure the console task completes

        _logger.LogInformation("TranslationLive service has stopped.");
    }
}