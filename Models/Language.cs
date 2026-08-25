namespace TranslationLive.Models
{
    public enum Language
    {
        English, // en-US
        Spanish, // es-ES
        French,  // fr-FR
        Russian, // ru-RU
        Korean,  // ko-KR
        Japanese, // ja-JP
        Chinese,  // zh-CN
        German    // de-DE
    }

    public static class LanguageExtensions
    {
        public static string ToCultureCode(this Language language)
        {
            return language switch
            {
                Language.English => "en-US",
                Language.Spanish => "es-ES",
                Language.French => "fr-FR",
                Language.Russian => "ru-RU",
                Language.Korean => "ko-KR",
                Language.Japanese => "ja-JP",
                Language.Chinese => "zh-CN",
                Language.German => "de-DE",
                _ => "en-US" // Default to English
            };
        }
    }
}
