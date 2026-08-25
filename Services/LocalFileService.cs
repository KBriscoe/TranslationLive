using System.Text.Json.Nodes;

/// <summary>
/// DI-registered implementation of <see cref="ILocalFileService"/>. Reading JSON is handled
/// by the interface's static <c>LoadJsonAsync</c> (usable without a DI container); this class
/// is the instance registered via DI so consumers can depend on <see cref="ILocalFileService"/>
/// and so future instance-level operations (e.g. a semaphore-guarded SaveJsonAsync, mirroring
/// the read/write pattern used in WasapiAudioStreamService.SaveLastUsedDeviceAsync) have a home.
/// </summary>
public class LocalFileService : ILocalFileService
{
    // Reserved for guarding future write operations against concurrent access.
    private readonly SemaphoreSlim _semaphore = new(1, 1);
}
