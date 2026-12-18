using TranslationLive.Speech;

namespace TranslationLive.Tests;

public class SpokenLanguageTests
{
    [Theory]
    [InlineData("Spanish", "¿Por qué me voy a arruinar la vida?", true)]
    [InlineData("Spanish", "Приходит пулта.", false)] // what Parakeet made of music in a Spanish stream
    [InlineData("Spanish", "...", false)]
    [InlineData("Russian", "Стрим на Twitch начался", true)]
    [InlineData("Russian", "Some man", false)]
    [InlineData("Auto", "哎呀！", true)]
    public void TextInAnotherAlphabetIsNotThisLanguage(string language, string text, bool could) =>
        Assert.Equal(could, SpokenLanguage.Find(language).CouldBe(text));
}
