using TranslationLive.Models;
using TranslationLive.Services.Interface;

namespace TranslationLive.Services
{
    public class DynamicTranslationSwitcher
    {
        private readonly TranslationServiceFactory _factory;
        private readonly IAudioStreamService _audioStreamService;
        private ITranslationService _currentTranslationService = null!;
        private readonly ILogger<DynamicTranslationSwitcher> _logger;

        public DynamicTranslationSwitcher(IAudioStreamService audioStreamService, TranslationServiceFactory factory, ILogger<DynamicTranslationSwitcher> logger)
        {
            _audioStreamService = audioStreamService;
            _factory = factory;
            _logger = logger;

            // Set the initial translation service to DeepL
            _currentTranslationService = _factory.GetTranslationService("DeepL");
            _audioStreamService.OnTextRecognized += HandleTextRecognized;
        }

        public ITranslationService GetCurrentTranslationService()
        {
            if (_currentTranslationService is null)
                throw new InvalidOperationException("No translation service is currently set.");

            return _currentTranslationService;
        }

        private void HandleTextRecognized(string text, Language language)
        {
            if (_currentTranslationService is not null)
            {
                _ = _currentTranslationService.TranslateAsync(text, language)
                    .ContinueWith(task =>
                    {
                        if (task.IsCompletedSuccessfully)
                        {
                            string translatedText = task.Result;
                            _logger.LogInformation("Translated Text: {translatedText}", translatedText);
                            // Handle the translated text (e.g., log it or display it)
                        }
                    });
            }
        }

        public void SwitchProvider(string provider)
        {
            // Unsubscribe the current translation service from the event
            if (_currentTranslationService is not null)
                _audioStreamService.OnTextRecognized -= HandleTextRecognized;

            // Get the new translation service
            _currentTranslationService = _factory.GetTranslationService(provider);

            // Subscribe the new translation service to the event
            _audioStreamService.OnTextRecognized += HandleTextRecognized;
        }

        // Not yet called from SwitchProvider(): target language is only known per-message
        // (passed into HandleTextRecognized), not at switch time, so wiring this in requires
        // checking it per-translation rather than per-switch. Left here as the capability
        // table for that check.
        private bool DoesProviderSupportLanguage(string provider, Language targetLanguage)
        {
            return provider switch
            {
                "Google" => true, // Google supports all languages
                "DeepL" => targetLanguage == Language.English || targetLanguage == Language.Russian || targetLanguage == Language.French || targetLanguage == Language.Japanese,
                _ => false
            };
        }
    }
}
