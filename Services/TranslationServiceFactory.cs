using Microsoft.Extensions.DependencyInjection;
using TranslationLive.Services.Interface;

namespace TranslationLive.Services
{
    public class TranslationServiceFactory
    {
        private readonly IServiceProvider _serviceProvider;

        public TranslationServiceFactory(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
        }

        public ITranslationService GetTranslationService(string provider)
        {
            return provider switch
            {
                "Google" => _serviceProvider.GetRequiredService<GoogleTranslationService>(),
                "DeepL" => _serviceProvider.GetRequiredService<DeepLTranslationService>(),
                _ => throw new ArgumentException("Invalid translation provider")
            };
        }
    }
}
