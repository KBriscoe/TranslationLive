using Microsoft.CognitiveServices.Speech;
using System.Text.Json;

namespace TranslationLive.Services.Extensions
{
    public static class SpeechResultExtensions
    {
        /// <summary>
        /// Extracts the average word-level confidence from a SpeechRecognitionResult.
        /// Returns null if no confidence values are available.
        /// </summary>
        public static double? GetAverageWordConfidence(this SpeechRecognitionResult result)
        {
            try
            {
                string? json = result.Properties.GetProperty(PropertyId.SpeechServiceResponse_JsonResult);

                using JsonDocument doc = JsonDocument.Parse(json);
                JsonElement root = doc.RootElement;

                if (!root.TryGetProperty("NBest", out var nbest) || nbest.ValueKind != JsonValueKind.Array || nbest.GetArrayLength() == 0)
                    return null;

                JsonElement firstNBest = nbest[0];
                if (!firstNBest.TryGetProperty("Words", out var words) || words.ValueKind != JsonValueKind.Array || words.GetArrayLength() == 0)
                    return null;

                List<double> confidences = words.EnumerateArray()
                                       .Where(w => w.TryGetProperty("Confidence", out _))
                                       .Select(w => w.GetProperty("Confidence").GetDouble())
                                       .ToList();

                return confidences.Count > 0 ? confidences.Average() : null;
            }
            catch
            {
                // Log the exception if needed
                return null;
            }
        }
    }
}
