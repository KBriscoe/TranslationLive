using TranslationLive.Models;

namespace TranslationLive.Services.Interface
{
    public interface IAudioStreamService
    {
        event Action<string, Language>? OnTextRecognized;
        List<AudioDevice> GetAudioDevices();
        Task SelectDeviceAsync(string deviceId);
        Task StartCaptureAsync();
        Task StopCaptureAsync();
    }
}
