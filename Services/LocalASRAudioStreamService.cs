using System.Net.Sockets;
using System.Net;
using System.Text;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.MediaFoundation;
using TranslationLive.Models;
using TranslationLive.Services.Interface;

namespace TranslationLive.Services
{
    public class LocalASRAudioStreamService : IAudioStreamService
    {
        private readonly IConfiguration _config;
        public event Action<string, Language>? OnTextRecognized;

        private bool _isRunning;
        private List<AudioDevice> _audioDevices = new List<AudioDevice>();
        private AudioDevice _deviceIdentifier = new(string.Empty, string.Empty);
        private WasapiCapture? _wasapiCapture;
        private readonly SemaphoreSlim _captureSemaphore = new(1, 1);
        private readonly Queue<byte> _audioBuffer = new();
        private readonly List<byte> _speechBuffer = new();
        private bool _isSpeechDetected = false;
        private int _silentFrames = 0;
        private readonly SemaphoreSlim _processSemaphore = new(1, 1);
        private Language _transcriptionLanguage = Language.English;
        private TcpClient? _tcpClient;
        private NetworkStream? _networkStream;

        public LocalASRAudioStreamService(IConfiguration config)
        {
            _config = config;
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
                _deviceIdentifier = device;
        }

        public async Task StartCaptureAsync()
        {
            _isRunning = true;
            await _captureSemaphore.WaitAsync();
            try
            {
                // Connect to ASR server and wait for READY
                const int maxAttempts = 20; // 20 x 250ms = 5 seconds
                int attempt = 0;
                bool connected = false;
                while (!connected && attempt < maxAttempts)
                {
                    try
                    {
                        _tcpClient = new TcpClient();
                        await _tcpClient.ConnectAsync("127.0.0.1", 50505);
                        connected = true;
                    }
                    catch (SocketException)
                    {
                        await Task.Delay(250);
                        attempt++;
                    }
                }
                if (!connected)
                    throw new Exception("Could not connect to Python ASR server after waiting for it to start.");
                
                if (_tcpClient == null)
                    throw new Exception("TCP client is null after connection attempt.");
                    
                _networkStream = _tcpClient.GetStream();

                // Wait for 'READY' message from Python server with timeout
                using (StreamReader reader = new(_networkStream, Encoding.UTF8, leaveOpen: true))
                {
                    var readTask = reader.ReadLineAsync();
                    var timeoutTask = Task.Delay(5000); // 5 second timeout
                    var completedTask = await Task.WhenAny(readTask, timeoutTask);
                    
                    if (completedTask == timeoutTask)
                        throw new Exception("Timeout waiting for READY message from ASR server. Check if Python server is running properly.");
                    
                    string? line = await readTask;
                    if (string.IsNullOrEmpty(line))
                        throw new Exception("ASR server closed connection without sending READY message. Check Python server logs.");
                    
                    if (!line.Trim().Equals("READY", StringComparison.OrdinalIgnoreCase))
                        throw new Exception($"ASR server did not signal readiness. Received: '{line}' (length: {line.Length})");
                }

                // Start audio capture
                using MMDeviceEnumerator enumerator = new();
                MMDevice device = enumerator.GetDevice(_deviceIdentifier.UniqueId.ToString());
                _wasapiCapture = new WasapiCapture(device)
                {
                    WaveFormat = new WaveFormat(_deviceIdentifier.SampleRate, 16, 1)
                };
                _wasapiCapture.DataAvailable += async (sender, args) =>
                {
                    try
                    {
                        int bytesPerFrame = _wasapiCapture.WaveFormat.BlockAlign;
                        int totalFrames = args.BytesRecorded / bytesPerFrame;
                        for (int frameIndex = 0; frameIndex < totalFrames; frameIndex++)
                        {
                            byte[] frame = new byte[bytesPerFrame];
                            Array.Copy(args.Buffer, frameIndex * bytesPerFrame, frame, 0, bytesPerFrame);
                            await ProcessAudioData(frame);
                        }
                    }
                    catch { }
                };
                _wasapiCapture.RecordingStopped += (sender, args) =>
                {
                    _wasapiCapture.Dispose();
                    _wasapiCapture = null;
                };
                _wasapiCapture.StartRecording();
            }
            finally
            {
                _captureSemaphore.Release();
            }
        }

        public async Task StopCaptureAsync()
        {
            _isRunning = false;
            await _captureSemaphore.WaitAsync();
            try
            {
                if (_wasapiCapture is not null)
                    _wasapiCapture.StopRecording();
                _networkStream?.Close();
                _tcpClient?.Close();
            }
            finally
            {
                _captureSemaphore.Release();
            }
        }

        private async Task ProcessAudioData(byte[] incomingData)
        {
            await _processSemaphore.WaitAsync();
            try
            {
                foreach (byte b in incomingData)
                    _audioBuffer.Enqueue(b);
                
                // Calculate frame size based on actual sample rate (20ms frames)
                int samplesPerFrame = _deviceIdentifier.SampleRate / 50; // 20ms = 1/50th of a second
                int frameSize = samplesPerFrame * 2; // 16-bit = 2 bytes per sample

                // Calculate silence limit for 2 seconds regardless of sample rate
                int silenceFrameLimit = _deviceIdentifier.SampleRate * 2 / samplesPerFrame; // 2 seconds worth of frames

                while (_audioBuffer.Count >= frameSize)
                {
                    byte[] frame = new byte[frameSize];
                    for (int i = 0; i < frameSize; i++)
                        frame[i] = _audioBuffer.Dequeue();
                    short[] signedSamples = new short[frame.Length / 2];
                    Buffer.BlockCopy(frame, 0, signedSamples, 0, frame.Length);
                    double frameEnergy = signedSamples.Select(sample => (double)(sample * sample)).Sum();
                    const double energyThreshold = 1e9;
                    if (frameEnergy > energyThreshold)
                    {
                        if (!_isSpeechDetected)
                        {
                            _isSpeechDetected = true;
                            _silentFrames = 0;
                            _speechBuffer.Clear();
                        }
                        _speechBuffer.AddRange(frame);
                    }
                    else if (_isSpeechDetected)
                    {
                        _silentFrames++;
                        _speechBuffer.AddRange(frame);
                        if (_silentFrames >= silenceFrameLimit)
                        {
                            _isSpeechDetected = false;
                            _silentFrames = 0;
                            byte[] speechSegment = _speechBuffer.ToArray();
                            _speechBuffer.Clear();
                            byte[] resampledAudio = ResampleAudio(speechSegment, _deviceIdentifier.SampleRate, 16000); // 16kHz for ASR
                            await SendAudioToASRAsync(resampledAudio);
                        }
                    }
                }
                const int maxBufferSize = 48000 * 10;
                if (_audioBuffer.Count > maxBufferSize)
                {
                    while (_audioBuffer.Count > maxBufferSize)
                        _audioBuffer.Dequeue();
                }
            }
            finally
            {
                _processSemaphore.Release();
            }
        }

        private async Task SendAudioToASRAsync(byte[] audioData)
        {
            if (_networkStream == null) return;
            // Send 4-byte big-endian length
            byte[] lengthBytes = BitConverter.GetBytes(IPAddress.HostToNetworkOrder(audioData.Length));
            await _networkStream.WriteAsync(lengthBytes, 0, 4);
            await _networkStream.WriteAsync(audioData, 0, audioData.Length);
            // Receive transcription
            using (var reader = new StreamReader(_networkStream, Encoding.UTF8, leaveOpen: true))
            {
                string? response = await reader.ReadLineAsync();
                if (!string.IsNullOrWhiteSpace(response))
                {
                    // Parse the response format: "word1|confidence1 word2|confidence2 ..."
                    var words = response.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    var wordList = new List<string>();
                    var confidenceScores = new List<float>();
                    
                    foreach (var wordWithConfidence in words)
                    {
                        if (wordWithConfidence.Contains('|'))
                        {
                            var parts = wordWithConfidence.Split('|', 2);
                            string word = parts[0];
                            
                            if (parts.Length > 1 && float.TryParse(parts[1], out float confidence))
                            {
                                // Convert from 0-100 scale to 0-1 scale if needed
                                if (confidence > 1.0f)
                                    confidence = confidence / 100f;
                                
                                wordList.Add(word);
                                confidenceScores.Add(confidence);
                            }
                            else
                            {
                                // If confidence parsing fails, include the word with default confidence
                                wordList.Add(word);
                                confidenceScores.Add(1.0f);
                            }
                        }
                        else
                        {
                            // Word without confidence score, include it with default confidence
                            wordList.Add(wordWithConfidence);
                            confidenceScores.Add(1.0f);
                        }
                    }
                    
                    if (wordList.Count > 0 && confidenceScores.Count > 0)
                    {
                        // Calculate overall confidence score, removing outliers
                        float overallConfidence = CalculateRobustConfidence(confidenceScores);

                        // Only process transcriptions with overall confidence >= 0.4 (40%)
                        if (overallConfidence >= 0.4f)
                        {
                            // Build transcription with low-confidence words wrapped in parentheses
                            var formattedWords = new List<string>();
                            for (int i = 0; i < wordList.Count; i++)
                            {
                                string word = wordList[i];
                                float confidence = confidenceScores[i];

                                // Wrap words with confidence < 0.4 (40%) in parentheses
                                if (confidence < 0.4f)
                                {
                                    formattedWords.Add($"({word})?");
                                }
                                else
                                {
                                    formattedWords.Add(word);
                                }
                            }
                            
                            string transcription = string.Join(" ", formattedWords);
                            OnTextRecognized?.Invoke(transcription, _transcriptionLanguage);
                        }
                        else
                        {
                            string transcription = string.Join(" ", wordList);
                            Console.WriteLine($"Discarded low-confidence transcription: '{transcription}' with confidence {overallConfidence:F2}");
                        }
                    }
                }
            }
        }

        private float CalculateRobustConfidence(List<float> confidenceScores)
        {
            if (confidenceScores.Count == 0) return 0f;
            if (confidenceScores.Count == 1) return confidenceScores[0];
            
            // Sort scores to identify outliers
            var sortedScores = confidenceScores.OrderBy(x => x).ToList();
            
            // Remove outliers using IQR method for datasets with 4+ scores
            if (sortedScores.Count >= 4)
            {
                int q1Index = sortedScores.Count / 4;
                int q3Index = 3 * sortedScores.Count / 4;
                float q1 = sortedScores[q1Index];
                float q3 = sortedScores[q3Index];
                float iqr = q3 - q1;
                float lowerBound = q1 - 1.5f * iqr;
                float upperBound = q3 + 1.5f * iqr;
                
                // Filter out outliers
                var filteredScores = sortedScores.Where(score => score >= lowerBound && score <= upperBound).ToList();
                
                // Use filtered scores if we still have enough data points
                if (filteredScores.Count >= 2)
                {
                    sortedScores = filteredScores;
                }
            }
            
            // Calculate mean of remaining scores
            return sortedScores.Average();
        }

        private byte[] ResampleAudio(byte[] inputBuffer, int inputSampleRate, int outputSampleRate)
        {
            using var inputStream = new MemoryStream(inputBuffer);
            using var outputStream = new MemoryStream();
            using var reader = new RawSourceWaveStream(inputStream, new WaveFormat(inputSampleRate, 16, 1));
            using var resampler = new MediaFoundationResampler(reader, new WaveFormat(outputSampleRate, 16, 1))
            {
                ResamplerQuality = 60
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
