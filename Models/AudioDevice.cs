namespace TranslationLive.Models
{
    public class AudioDevice(string name, string uniqueId, int sampleRate = 8000, int channels = 1)
    {
        /// <summary>
        /// The name of the audio device (e.g., "Microphone (Realtek Audio)").
        /// </summary>
        public string Name { get; set; } = name;

        /// <summary>
        /// A unique identifier for the audio device.
        /// </summary>
        public string UniqueId { get; set; } = uniqueId;

        /// <summary>
        /// The sample rate supported by the audio device.
        /// </summary>
        public int SampleRate { get; set; } = sampleRate;

        /// <summary>
        /// The number of channels supported by the audio device.
        /// </summary>
        public int Channels { get; set; } = channels;
    }
}
