namespace TranslationLive.Audio;

/// <summary>
/// The numbered sources. Numbers only start over when the whole list is shown. In between, new sources get the
/// next number and a closed one's isn't reused, so a number can't change meaning while it's being typed.
/// </summary>
public sealed class SourceList
{
    // Browsers and games drop a stream and open it again all the time (an ad, a seek, a new scene).
    private static readonly TimeSpan GoneAfter = TimeSpan.FromSeconds(4);

    private readonly List<Entry> _entries = [];
    private int _lastNumber;

    /// <summary>The whole list, numbered from 1: apps, then outputs, then microphones.</summary>
    public List<string> Renumber()
    {
        List<Entry> sorted = [.. _entries.OrderBy(e => e.Source.Kind)];
        _entries.Clear();
        _entries.AddRange(sorted);
        _lastNumber = 0;
        _entries.ForEach(e => e.Number = ++_lastNumber);
        return _entries.ConvertAll(e => $"[{e.Number}] {e.Source}");
    }

    public SoundSource? Find(int number) => _entries.Find(e => e.Number == number)?.Source;

    /// <returns>A line for each source that appeared, changed its title or closed.</returns>
    public List<string> Update(IReadOnlyList<SoundSource> now, DateTime time)
    {
        var changes = new List<string>();
        List<SoundSource> unmatched = [.. now];

        foreach (Entry entry in _entries)
        {
            SoundSource? same = unmatched.Find(s => s.Kind == entry.Source.Kind && s.Id == entry.Source.Id);
            if (same is null) continue;
            unmatched.Remove(same);
            if (same != entry.Source) changes.Add($"[{entry.Number}] {same}");
            entry.Source = same;
            entry.Seen = time;
        }
        foreach (Entry entry in _entries.Where(e => e.Seen != time))
        {
            SoundSource? back = unmatched.Find(s => s with { Id = "" } == entry.Source with { Id = "" });
            if (back is null) continue;
            unmatched.Remove(back);
            entry.Source = back;
            entry.Seen = time;
        }
        foreach (Entry entry in _entries.FindAll(e => time - e.Seen >= GoneAfter))
        {
            _entries.Remove(entry);
            changes.Add($"[{entry.Number}] closed: {entry.Source}");
        }
        foreach (SoundSource source in unmatched)
        {
            var entry = new Entry { Number = ++_lastNumber, Source = source, Seen = time };
            _entries.Add(entry);
            changes.Add($"[{entry.Number}] {source}");
        }
        return changes;
    }

    private sealed class Entry
    {
        public required int Number { get; set; }
        public required SoundSource Source { get; set; }
        public DateTime Seen { get; set; }
    }
}
