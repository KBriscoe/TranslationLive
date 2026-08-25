using TranslationLive.Services;
using TranslationLive.Services.Interface;

public static class SingletonServiceExtensions
{
    public static IServiceCollection AddSingletonServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(new HttpClient());
        // services.AddSingleton<IAudioStreamService, WasapiAudioStreamService>();
        // services.AddSingleton<WasapiAudioStreamService>(serviceProvider => (WasapiAudioStreamService)serviceProvider.GetRequiredService<IAudioStreamService>());
        // services.AddSingleton<IAudioStreamService, AzureSTTAudioStreamService>();
        // services.AddSingleton<AzureSTTAudioStreamService>(serviceProvider => (AzureSTTAudioStreamService)serviceProvider.GetRequiredService<IAudioStreamService>());
        services.AddSingleton<IAudioStreamService, LocalASRAudioStreamService>();
        services.AddSingleton(serviceProvider => (LocalASRAudioStreamService)serviceProvider.GetRequiredService<IAudioStreamService>());
        services.AddSingleton<ILocalFileService, LocalFileService>();
        services.AddSingleton<ConsoleCommandProcessor>();
        services.AddSingleton<TranslationServiceFactory>();
        services.AddSingleton<GoogleTranslationService>();
        services.AddSingleton<DeepLTranslationService>();
        services.AddSingleton<DynamicTranslationSwitcher>();

        
        return services;
    }
}