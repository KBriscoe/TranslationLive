using TranslationLive.Audio;

namespace TranslationLive.Tests;

public class SoundSourceTests
{
    [Fact]
    public void AppsAreNamedEvenWhenTheyGiveNoName()
    {
        List<SoundSource> apps = SoundSource.ParseApps("""
            [{"index":7,"properties":{"application.name":"Spotify","media.name":"Spotify"}},
             {"index":8,"properties":{"node.name":"game.exe","media.name":"audio stream"}},
             {"index":9,"properties":{}}]
            """);

        Assert.Equal(["App: Spotify", "App: game.exe (audio stream)", "App: Unknown app"], apps.Select(a => a.ToString()));
        Assert.Equal("8", apps[1].Id);
    }

    [Fact]
    public void MonitorsAreOutputsAndComeBeforeMicrophones()
    {
        List<SoundSource> sources = SoundSource.ParseSources("""
            [{"name":"alsa_input.usb","description":"Scarlett 2i2"},
             {"name":"alsa_output.usb.monitor","description":"Monitor of Nommo Chroma"}]
            """);

        Assert.Equal(["Everything playing on: Nommo Chroma", "Microphone: Scarlett 2i2"], sources.Select(s => s.ToString()));
    }

    [Fact]
    public void AnEndedStreamIsFollowedButNeverToAnotherTab()
    {
        SoundSource Tab(string title, string id) => new(SourceKind.App, "Firefox", title, id);
        SoundSource video = Tab("Stream", "1"), otherTab = Tab("Music", "2");
        HashSet<string> others = ["1", "2"];

        Assert.Null(video.Next([otherTab], others));
        Assert.Equal("4", video.Next([otherTab, Tab("Ad", "3"), Tab("Stream", "4")], others)?.Id);
        Assert.Equal("5", video.Next([otherTab, Tab("Next video", "5")], others)?.Id);
    }
}
