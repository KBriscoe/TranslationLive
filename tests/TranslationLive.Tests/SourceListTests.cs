using TranslationLive.Audio;

namespace TranslationLive.Tests;

public class SourceListTests
{
    private static readonly DateTime Start = new(2026, 1, 1);

    private static SoundSource Tab(string title, string id) => new(SourceKind.App, "Firefox", title, id);

    [Fact]
    public void NumbersOnlyMoveWhenTheWholeListIsShown()
    {
        var list = new SourceList();
        list.Update([Tab("A", "1"), Tab("B", "2")], Start);

        Assert.Empty(list.Update([Tab("B", "2")], Start.AddSeconds(2))); // may come back
        Assert.Equal(["[1] closed: App: Firefox (A)"], list.Update([Tab("B", "2")], Start.AddSeconds(4)));
        Assert.Equal(["[3] App: Firefox (C)"], list.Update([Tab("C", "3"), Tab("B", "2")], Start.AddSeconds(6)));
        Assert.Null(list.Find(1));
        Assert.Equal("B", list.Find(2)?.Detail);

        Assert.Equal(["[1] App: Firefox (B)", "[2] App: Firefox (C)"], list.Renumber());
        Assert.Equal("C", list.Find(2)?.Detail);
    }

    [Fact]
    public void AStreamThatReopensKeepsItsNumber()
    {
        var list = new SourceList();
        list.Update([Tab("A", "1")], Start);
        list.Update([], Start.AddSeconds(2));

        Assert.Empty(list.Update([Tab("A", "9")], Start.AddSeconds(3)));
        Assert.Equal("9", list.Find(1)?.Id);
    }

    [Fact]
    public void ANewTitleIsShownUnderTheSameNumber()
    {
        var list = new SourceList();
        list.Update([Tab("Video 1", "1")], Start);

        Assert.Equal(["[1] App: Firefox (Video 2)"], list.Update([Tab("Video 2", "1")], Start.AddSeconds(2)));
    }
}
