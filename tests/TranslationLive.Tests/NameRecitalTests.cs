using TranslationLive.Speech;

namespace TranslationLive.Tests;

public class NameRecitalTests
{
    private static readonly string[] Names = ["齐念", "俞欣媚", "欣媚", "赵婷婷", "婷婷", "林与", "林菲菲", "菲菲", "Lily"];

    [Theory]
    [InlineData("齐念 俞欣媚 欣媚 赵婷婷 婷婷。", true)]
    [InlineData("林与林菲菲、菲菲 Lily。", true)]
    [InlineData("齐念，婷婷！", false)]                       // calling two people
    [InlineData("齐念，欣媚和婷婷都在等你回家吃饭呢。", false)] // three names in a real sentence
    [InlineData("你说什么呢？", false)]
    public void OnlyAListOfNamesIsARecital(string text, bool recital) => Assert.Equal(recital, NameRecital.Is(text, Names));
}
