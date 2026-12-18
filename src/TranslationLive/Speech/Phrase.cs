namespace TranslationLive.Speech;

/// <param name="Start">Where it starts in the sound heard so far.</param>
/// <param name="HeardAt">When the phrase was complete, to measure how far behind the translation is.</param>
public sealed record Phrase(TimeSpan Start, float[] Samples, DateTime HeardAt);
