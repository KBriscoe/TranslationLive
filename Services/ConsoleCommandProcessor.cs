using TranslationLive.Models;
using TranslationLive.Services.Interface;

namespace TranslationLive.Services
{
    public class ConsoleCommandProcessor
    {
        private readonly ILogger<ConsoleCommandProcessor> _logger;
        private readonly IAudioStreamService _audioStreamService;
        private readonly DynamicTranslationSwitcher _translationSwitcher;

        public ConsoleCommandProcessor(ILogger<ConsoleCommandProcessor> logger, IAudioStreamService audioStreamService, DynamicTranslationSwitcher translationSwitcher)
        {
            _logger = logger;
            _audioStreamService = audioStreamService;
            _translationSwitcher = translationSwitcher;
        }

        public Task StartProcessingAsync(CancellationToken stoppingToken)
        {
            return Task.Run(async () =>
            {
                while (!stoppingToken.IsCancellationRequested)
                {
                    string? input = Console.ReadLine();
                    if (!string.IsNullOrWhiteSpace(input))
                    {
                        string[] parts = input.Trim().Split(' ', 2);
                        string baseCommand = parts[0].ToLower();
                        string[] arguments = parts.Length > 1 ? parts[1].Split(' ') : Array.Empty<string>();

                        _logger.LogInformation($"Command received: {baseCommand}");
                        await ProcessCommand(baseCommand, arguments);
                    }
                }
            }, stoppingToken);
        }

        private async Task ProcessCommand(string command, string[] arguments)
        {
            switch (command)
            {
                case "listen":
                    _logger.LogInformation("Starting to listen...");
                    await _audioStreamService.StartCaptureAsync();
                    break;
                case "stop":
                    _logger.LogInformation("Stopping listening...");
                    await _audioStreamService.StopCaptureAsync();
                    break;
                case "list":
                    if (arguments.Length > 0 && arguments[0] == "devices")
                    {
                        List<AudioDevice> devices = _audioStreamService.GetAudioDevices();
                        _logger.LogInformation("Available audio devices:");
                        for (int i = 0; i < devices.Count; i++)
                            _logger.LogInformation($"[{i}] {devices[i].Name} (ID: {devices[i].UniqueId})");
                    }
                    else
                        _logger.LogWarning("Invalid command. Did you mean 'list devices'?");
                    break;
                case "use":
                    if (arguments.Length > 1 && arguments[0] == "device" && int.TryParse(arguments[1], out int index))
                    {
                        List<AudioDevice> availableDevices = _audioStreamService.GetAudioDevices();
                        if (index >= 0 && index < availableDevices.Count)
                        {
                            await _audioStreamService.SelectDeviceAsync(availableDevices[index].Name);
                            _logger.LogInformation($"Selected device: {availableDevices[index].Name}");
                        }
                        else
                            _logger.LogWarning("Invalid device index.");
                    }
                    else
                        _logger.LogWarning("Invalid command format. Use 'use device <index>'.");
                    break;
                case "switch":
                    if (arguments.Length > 0)
                    {
                        string provider = arguments[0];
                        try
                        {
                            _translationSwitcher.SwitchProvider(provider);
                            _logger.LogInformation($"Switched to {provider} translation service.");
                        }
                        catch (ArgumentException ex)
                        {
                            _logger.LogWarning(ex.Message);
                        }
                    }
                    else
                    {
                        _logger.LogWarning("Please specify a provider (e.g., 'switch Google' or 'switch DeepL').");
                    }
                    break;
                default:
                    _logger.LogWarning($"Unknown command: {command}");
                    break;
            }
        }
    }
}
