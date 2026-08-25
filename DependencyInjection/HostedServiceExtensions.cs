using TranslationLive;
using TranslationLive.Services;

public static class HostedServiceExtensions
{
    public static IServiceCollection AddHostedServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHostedService<TranslationLiveApplication>();

        // AzureSTTAudioStreamService is an alternate IAudioStreamService implementation
        // (direct WASAPI mic -> Azure Speech, no local ASR server required). It is not
        // currently wired up as the active IAudioStreamService (see SingletonServiceExtensions),
        // so it is left unregistered here rather than idling as a hosted service that nothing
        // can reach. Re-enable this line to run it standalone instead of LocalASRAudioStreamService.
        // services.AddHostedService<AzureSTTAudioStreamService>();

        return services;
    }
}