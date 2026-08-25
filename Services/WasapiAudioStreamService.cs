using System.Text.Json.Nodes;
using TranslationLive.Models;
using TranslationLive.Services.Interface;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.MediaFoundation;
using Microsoft.CognitiveServices.Speech;
using Microsoft.CognitiveServices.Speech.Audio;

namespace TranslationLive.Services
{
    public class WasapiAudioStreamService(ILogger<WasapiAudioStreamService> logger, IConfiguration config, ILocalFileService localFileService) : BackgroundService, IAudioStreamService
    {
        private readonly ILogger<WasapiAudioStreamService> _logger = logger;
        private readonly IConfiguration _config = config;
        private readonly ILocalFileService _localFileService = localFileService;
        public AudioDevice _deviceIdentifier = new(string.Empty, string.Empty); // Stores the unique ID or name of the selected device
        private WasapiCapture? _wasapiCapture;
        private readonly SemaphoreSlim _captureSemaphore = new(1, 1);
        private readonly Queue<byte> _audioBuffer = new();
        private readonly List<byte> _speechBuffer = new();
        private bool _isSpeechDetected = false;
        private int _silentFrames = 0;
        private readonly SemaphoreSlim _processSemaphore = new(1, 1);
        private Language _transcriptionLanguage = Language.Russian;
        private Language _targetLanguage = Language.English;

        public event Action<string, Language>? OnTextRecognized;

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("WasapiAudioStreamService started. Initializing audio device...");

            // Get friendly name of devices available on this machine.
            List<AudioDevice> deviceNames = GetAudioDevices();

            string? lastUsed = _config["AudioSource:LastUsed"];
            if (string.IsNullOrEmpty(lastUsed) || !deviceNames.Any(d => d.Name.Equals(lastUsed)))
                await SelectDeviceAsync(deviceNames.Count > 0 ? deviceNames[0].Name : string.Empty);
            else
                await SelectDeviceAsync(lastUsed);

            while (!stoppingToken.IsCancellationRequested)
                await Task.Delay(1000, stoppingToken);

            _logger.LogInformation("WasapiAudioStreamService stopped.");
        }

        public List<AudioDevice> GetAudioDevices()
        {
            List<AudioDevice> devices = new();
            using MMDeviceEnumerator enumerator = new();

            foreach (MMDevice device in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
                devices.Add(new AudioDevice(device.FriendlyName, device.ID, sampleRate: device.AudioClient.MixFormat.SampleRate, channels: device.AudioClient.MixFormat.Channels));

            return devices;
        }

        public async Task SelectDeviceAsync(string deviceName)
        {
            AudioDevice? device = GetAudioDevices().FirstOrDefault(d => d.Name == deviceName);
            if (device is not null && !string.IsNullOrEmpty(device.Name))
            {
                _deviceIdentifier = device;
                await SaveLastUsedDeviceAsync(device.Name);
                _logger.LogInformation("Using selected audio source: {DeviceName}", device.Name);
            }
            else
            {
                _logger.LogWarning("Device '{DeviceName}' not found or has no name. Retaining previous device: {PreviousDevice}", deviceName, _deviceIdentifier.Name);
            }
        }

        public async Task StartCaptureAsync()
        {
            if (Equals(_deviceIdentifier.UniqueId, string.Empty))
            {
                _logger.LogWarning("No audio device selected. Cannot start capture.");
                return;
            }

            await _captureSemaphore.WaitAsync();
            try
            {
                using MMDeviceEnumerator enumerator = new();
                MMDevice device = enumerator.GetDevice(_deviceIdentifier.UniqueId.ToString());

                _wasapiCapture = new WasapiCapture(device)
                {
                    WaveFormat = new WaveFormat(_deviceIdentifier.SampleRate, 16, 1) // Use device sample rate
                };
                _wasapiCapture.DataAvailable += async (sender, args) =>
                {
                    try
                    {
                        // Ensure all available data is processed
                        int bytesPerFrame = _wasapiCapture.WaveFormat.BlockAlign;
                        int totalFrames = args.BytesRecorded / bytesPerFrame;

                        for (int frameIndex = 0; frameIndex < totalFrames; frameIndex++)
                        {
                            byte[] frame = new byte[bytesPerFrame];
                            Array.Copy(args.Buffer, frameIndex * bytesPerFrame, frame, 0, bytesPerFrame);

                            // Process each frame individually
                            await ProcessAudioData(frame);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error while processing audio data.");
                    }
                };

                _wasapiCapture.RecordingStopped += (sender, args) =>
                {
                    _logger.LogInformation("Recording capture stopped.");
                    _wasapiCapture.Dispose();
                    _wasapiCapture = null;
                };

                _wasapiCapture.StartRecording();
                _logger.LogInformation($"Started audio capture on device: {_deviceIdentifier}");
                _logger.LogInformation("Capture format: {0}", _wasapiCapture.WaveFormat);
                _logger.LogInformation("Device-reported sample rate: {0} Hz", _deviceIdentifier.SampleRate);
                _logger.LogInformation("Windows audio subsystem sample rate: {0} Hz", device.AudioClient.MixFormat.SampleRate);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to start audio capture.");
            }
            finally
            {
                _captureSemaphore.Release();
            }
        }

        public async Task StopCaptureAsync()
        {
            await _captureSemaphore.WaitAsync();
            try
            {
                if (_wasapiCapture is not null)
                    _wasapiCapture.StopRecording();
                else
                    _logger.LogWarning("No active audio capture to stop.");
            }
            finally
            {
                _logger.LogInformation("Audio capture stopped.");
                _captureSemaphore.Release();
            }
        }

        private async Task ProcessAudioData(byte[] incomingData)
        {
            await _processSemaphore.WaitAsync();
            try
            {
                // Add incoming data to the buffer
                foreach (byte b in incomingData)
                    _audioBuffer.Enqueue(b);

                int frameSize = 960; // 20ms of audio at 48kHz, mono, 16-bit PCM

                // Process frames from the buffer
                while (_audioBuffer.Count >= frameSize)
                {
                    byte[] frame = new byte[frameSize];
                    for (int i = 0; i < frameSize; i++)
                        frame[i] = _audioBuffer.Dequeue();

                    // Calculate frame energy
                    short[] signedSamples = new short[frame.Length / 2];
                    Buffer.BlockCopy(frame, 0, signedSamples, 0, frame.Length);
                    double frameEnergy = signedSamples.Select(sample => (double)(sample * sample)).Sum();

                    // Define thresholds
                    const double energyThreshold = 1e9; // Adjust this value as needed
                    const int silenceFrameLimit = 500; // Adjusted to 5 seconds of silence

                    if (frameEnergy > energyThreshold)
                    {
                        if (!_isSpeechDetected)
                        {
                            _isSpeechDetected = true;
                            _silentFrames = 0; // Reset silent frame counter
                            _speechBuffer.Clear(); // Clear the buffer to avoid duplication
                        }

                        _speechBuffer.AddRange(frame);
                        _logger.LogInformation("Speech detected: {0} bytes", frame.Length);
                    }
                    else if (_isSpeechDetected)
                    {
                        _silentFrames++;

                        // Add silent frames to the speech buffer
                        _speechBuffer.AddRange(frame);

                        if (_silentFrames >= silenceFrameLimit)
                        {
                            _isSpeechDetected = false;
                            _silentFrames = 0;

                            // Send the buffered speech segment to Azure
                            byte[] speechSegment = _speechBuffer.ToArray();
                            _speechBuffer.Clear();
                            _logger.LogInformation("Detected speech segment of {0} bytes. Resampling and sending to Azure...", speechSegment.Length);

                            byte[] resampledAudio = ResampleAudio(speechSegment, _deviceIdentifier.SampleRate,  _deviceIdentifier.SampleRate);
                            // We can use this implementation for local processing.
                            // Save the speech segment as a WAV file
                            // string wavFilePath = Path.Combine(Path.GetTempPath(), $"speech_segment_{DateTime.Now:yyyyMMdd_HHmmss}.wav");
                            // await SaveSpeechSegmentAsWav(speechSegment, wavFilePath);

                            // Uncomment the following line to send to Azure
                            await SendAudioToAzureAsync(resampledAudio);
                        }
                    }
                }

                // Drop old data if the buffer grows too large
                const int maxBufferSize = 48000 * 10; // Maximum buffer size in bytes (10 seconds of audio at 48kHz)
                if (_audioBuffer.Count > maxBufferSize)
                {
                    _logger.LogWarning("Buffer overflow. Dropping old data.");
                    while (_audioBuffer.Count > maxBufferSize)
                        _audioBuffer.Dequeue();
                }
            }
            finally
            {
                _processSemaphore.Release();
            }
        }

        private Task SaveSpeechSegmentAsWav(byte[] audioData, string filePath)
        {
            try
            {
                // Use the original device sample rate for saving
                int targetSampleRate = _deviceIdentifier.SampleRate;
                byte[] resampledAudio = ResampleAudio(audioData, _deviceIdentifier.SampleRate, targetSampleRate);

                // Save the resampled audio as a WAV file
                using WaveFileWriter waveFileWriter = new(filePath, new WaveFormat(targetSampleRate, 16, 1));
                {
                    waveFileWriter.Write(resampledAudio, 0, resampledAudio.Length);
                }
                _logger.LogInformation("Saved speech segment as WAV file with consistent sample rate: {0}", filePath);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to save resampled speech segment as WAV file.");
            }

            return Task.CompletedTask;
        }

        private async Task SendAudioToAzureAsync(byte[] audioData)
        {
            try
            {
                // Log the total size of the audio data
                _logger.LogInformation("Sending audio data to Azure. Total size: {0} bytes", audioData.Length);

                // Load Azure Speech configuration
                SpeechConfig speechConfig = SpeechConfig.FromSubscription(_config["AzureSpeech:Key"], _config["AzureSpeech:Region"]);

                speechConfig.SpeechRecognitionLanguage = _transcriptionLanguage.ToCultureCode();

                // Enable detailed output and word-level confidence
                speechConfig.OutputFormat = OutputFormat.Detailed;

                // Set Azure silence timeout to 2 seconds
                //config.SetProperty("Speech_SegmentationSilenceTimeoutMs", "2000");

                // Create an audio stream from the byte array
                using PushAudioInputStream audioInputStream = AudioInputStream.CreatePushStream();
                using AudioConfig audioConfig = AudioConfig.FromStreamInput(audioInputStream);
                using SpeechRecognizer recognizer = new(speechConfig, audioConfig);

                int blockAlign = _wasapiCapture?.WaveFormat.BlockAlign ?? 2; // Default to 2 bytes for mono, 16-bit PCM
                int sampleRate = _wasapiCapture?.WaveFormat.SampleRate ?? 16000; // Default to 16 kHz
                int chunkSize = (sampleRate / 1000) * 20 * blockAlign; // 20ms of audio
                _logger.LogInformation("Chunk Size: {0}, BlockAlign: {1}, SampleRate: {2}", chunkSize, blockAlign, sampleRate);
                foreach (byte[]? chunk in audioData.Chunk(chunkSize))
                {
                    audioInputStream.Write(chunk.ToArray());
                }
                audioInputStream.Close();

                // Start recognition
                SpeechRecognitionResult result = await recognizer.RecognizeOnceAsync();

                // Handle the result
                if (result.Reason == ResultReason.RecognizedSpeech)
                    _logger.LogInformation("Recognized Speech: {0}", result.Text);
                else
                    _logger.LogWarning("Speech recognition failed: {0}", result.Reason);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error while sending audio data to Azure.");
            }
        }

        public async Task SaveLastUsedDeviceAsync(string deviceName)
        {
            try
            {
                string environment = _config.GetValue<string>("DOTNET_ENVIRONMENT", "Production");
                string filePath = $"appsettings.{environment}.json";

                if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                {
                    _logger.LogWarning("Configuration file not found for environment '{Environment}': {FilePath}", environment, filePath);
                    return;
                }

                JsonObject jsonObj = await ILocalFileService.LoadJsonAsync(filePath);

                if (!jsonObj.TryGetPropertyValue("AudioSource", out JsonNode? audioSourceNode) || audioSourceNode is not JsonObject audioSource)
                {
                    audioSource = new JsonObject();
                    jsonObj["AudioSource"] = audioSource;
                }

                audioSource["LastUsed"] = deviceName;

                string output = jsonObj.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
                await File.WriteAllTextAsync(filePath, output);

                _logger.LogInformation("Updated LastUsed device to: {DeviceName} in environment '{Environment}'", deviceName, environment);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while saving the last used device.");
            }
        }

        private byte[] ResampleAudio(byte[] inputBuffer, int inputSampleRate, int outputSampleRate)
        {
            using var inputStream = new MemoryStream(inputBuffer);
            using var outputStream = new MemoryStream();

            using var reader = new RawSourceWaveStream(inputStream, new WaveFormat(inputSampleRate, 16, 1));
            using var resampler = new MediaFoundationResampler(reader, new WaveFormat(outputSampleRate, 16, 1))
            {
                ResamplerQuality = 60 // High quality resampling
            };

            byte[] buffer = new byte[1024];
            int bytesRead;
            while ((bytesRead = resampler.Read(buffer, 0, buffer.Length)) > 0)
            {
                outputStream.Write(buffer, 0, bytesRead);
            }

            return outputStream.ToArray();
        }
    }
}
