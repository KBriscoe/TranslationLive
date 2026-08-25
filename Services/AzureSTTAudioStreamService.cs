using Microsoft.CognitiveServices.Speech;
using Microsoft.CognitiveServices.Speech.Audio;
using TranslationLive.Services.Extensions;
using TranslationLive.Services.Interface;
using TranslationLive.Models;

namespace TranslationLive.Services
{
    public class AzureSTTAudioStreamService(ILogger<AzureSTTAudioStreamService> logger, IConfiguration config) : BackgroundService, IAudioStreamService
    {
        private readonly ILogger<AzureSTTAudioStreamService> _logger = logger;
        private readonly IConfiguration _config = config;
        private SpeechRecognizer? _recognizer;
        private Language _transcriptionLanguage = Language.Russian;
        private Language _targetLanguage = Language.English;

        // Event to export recognized text
        public event Action<string, Language>? OnTextRecognized;

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("AzureSTTAudioStreamService started. Initializing audio device...");

            while (!stoppingToken.IsCancellationRequested)
                await Task.Delay(1000, stoppingToken);

            _logger.LogInformation("AzureSTTAudioStreamService stopped.");
        }

        public List<AudioDevice> GetAudioDevices()
        {
            _logger.LogInformation("AzureSTTAudioStreamService does not support listing audio devices.");
            return new List<AudioDevice>();
        }

        public async Task SelectDeviceAsync(string deviceId)
        {
            _logger.LogInformation("AzureSTTAudioStreamService does not support selecting audio devices.");
            await Task.CompletedTask;
        }

        public async Task StartCaptureAsync()
        {
            _logger.LogInformation("Starting Azure Speech-to-Text capture.");

            try
            {
                SpeechConfig speechConfig = SpeechConfig.FromSubscription(_config["AzureSpeech:Key"], _config["AzureSpeech:Region"]);

                // Set recognition language
                speechConfig.SpeechRecognitionLanguage = _transcriptionLanguage.ToCultureCode();

                // Enable detailed output and word-level confidence
                speechConfig.OutputFormat = OutputFormat.Detailed;
                speechConfig.SetServiceProperty("wordLevelConfidence", "true", ServicePropertyChannel.UriQueryParameter);

                AudioConfig audioConfig = AudioConfig.FromDefaultMicrophoneInput();
                _recognizer = new SpeechRecognizer(speechConfig, audioConfig);

                _recognizer.Recognized += (s, e) =>
                {
                    try
                    {
                        if (e.Result.Reason == ResultReason.RecognizedSpeech)
                        {
                            double? avgConfidence = e.Result.GetAverageWordConfidence();

                            if (avgConfidence.HasValue && avgConfidence.Value >= 0.5 && ValidateTranscription(e.Result.Text)) // Confidence threshold set to 0.5
                            {
                                _logger.LogInformation("Valid transcription: {Text} (Average Confidence: {Confidence:F2})", e.Result.Text, avgConfidence.Value);
                                OnTextRecognized?.Invoke(e.Result.Text, _targetLanguage); // Raise event with recognized text
                            }
                            else
                            {
                                _logger.LogWarning("Invalid transcription discarded: {Text} (Average Confidence: {Confidence:F2})", e.Result.Text, avgConfidence ?? 0.0);
                            }
                        }
                        else
                        {
                            _logger.LogWarning("Speech recognition failed: {Reason}", e.Result.Reason);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error processing Recognized event.");
                    }
                };

                _recognizer.Canceled += (s, e) =>
                {
                    _logger.LogWarning("Recognition canceled: {Reason}", e.Reason);
                    if (e.Reason == CancellationReason.Error)
                    {
                        _logger.LogError("Error details: {ErrorDetails}", e.ErrorDetails);
                    }
                };

                _recognizer.SessionStopped += (s, e) =>
                {
                    _logger.LogInformation("Recognition session stopped.");
                };

                await _recognizer.StartContinuousRecognitionAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error starting Azure Speech-to-Text capture.");
                throw;
            }
        }

        public async Task StopCaptureAsync()
        {
            if (_recognizer != null)
            {
                _logger.LogInformation("Stopping Azure Speech-to-Text capture.");
                await _recognizer.StopContinuousRecognitionAsync();
                _recognizer.Dispose();
                _recognizer = null;
            }
            else
            {
                _logger.LogWarning("StopCapture called, but recognizer is not initialized.");
            }
        }

        private bool ValidateTranscription(string text)
        {
            // Extension point: plug in additional acceptance rules here (e.g. profanity
            // filtering, minimum length, repeated-word detection) beyond the confidence
            // threshold already applied by the caller. Currently a pass-through.
            return true;
        }
    }
}
